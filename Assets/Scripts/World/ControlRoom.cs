using System.Collections.Generic;
using UnityEngine;

// Chapitre 15.3 (V0.6.14, V0.7) : la Control Room. Dans le Hub de départ, caché derrière l'Écran des Logs, un tunnel circulaire,
// noir et obscur, s'enfonce vers le sud (hors du labyrinthe). La musique s'y efface progressivement et revient dans le Hub.
// À 10 m de l'entrée, une porte métallique de laboratoire, qui ne s'ouvre qu'avec la Carte Magnétique 1 (l'objet est
// consommé). Derrière : la Control Room, salle de 12 x 18 m (V0.7.8 ; 12 m de la sortie du tunnel au mur du fond), sans musique,
// murs, plafond et sol noirs, l'enseigne
// "Control Room" au mur (comme la Neutral Room et l'Acquisition Room).
// Tout est construit dans le repère du Hub 1 (son centre à l'origine, le sud vers -Z).
// V0.7.2 (Note 07) : le tube est fait de segments de tunnel en béton (modèle Meshy, Resources/Art/TunnelBeton), aux mêmes
// dimensions, toujours aussi sombre ; des pellicules de poussière en tombent. La porte, au fond, reprend le modèle de la porte
// de la Neutral Room (porte blindée).
// V0.7.4 : à gauche en entrant (à l'est), une seconde porte de laboratoire, ouverte par la Carte Magnétique 2, mène au Vestiaire
// (couloir éclairé par 3 néons, penderie à cintres sur sa longueur), qui donne sur l'Ascenseur (vieil ascenseur des années
// 1980, défectueux et saboté) et, en face, sur la porte entrouverte du Bureau L.I.V. (un néon).
// V0.7.5 : sous l'enseigne, le grand écran (ControlScreen), relié au promontoire de la Cloche, et son tableau de bord.
public static partial class ControlWing
{
    // Tout le tunnel est surélevé : son ouverture reste cachée derrière l'Écran des Logs (de 0,7 m à 4,4 m de haut).
    // On y entre d'un saut (un saut atteint environ 1,08 m).
    public const float Elevation = 0.95f;
    // V0.7.7 (Note 02) : calque du sol du tunnel. Les lampes du chapiteau (sans ombres) l'éclairaient à travers le mur et le
    // teintaient de brun : elles ignorent ce calque, et le sol garde le noir de la Control Room.
    public const int TunnelFloorLayer = 29;
    const float TunnelRadius = 1.5f, TunnelAxis = 1f;            // tube de 3 m de diamètre, sol plat à 1 m sous son axe
    static float FloorHalf => Mathf.Sqrt(TunnelRadius * TunnelRadius - TunnelAxis * TunnelAxis);   // 1,12 m
    static float TunnelTop => TunnelAxis + TunnelRadius;          // 2,5 m
    const float WallInner = WorldBuilder.HubRadius, WallOuter = WorldBuilder.HubRadius + 0.3f, HubWallHeight = 5f;
    const float DoorWidth = 1.3f, DoorHeight = 2.15f, DoorThickness = 0.12f, PlateThickness = 0.2f;
    static float DoorZ => -(WallOuter + GameRules.TunnelDoorDistance);
    static float RoomNorth => DoorZ - 1f;
    static float RoomSouth => RoomNorth - GameRules.ControlRoomLength;

    // Facteur de silence de la musique (0 : rien, 1 : silence) selon la position du personnage : 0 dans le Hub, puis de plus
    // en plus fort sur les premiers mètres du tunnel ; 1 au-delà et dans la Control Room.
    public static float MusicSilence(Vector3 world)
    {
        Vector3 d = world - WorldBuilder.HubCenter(1) - Vector3.up * Elevation;
        if (d.z > -WallInner || d.z < RoomSouth - 2f || d.x < -GameRules.ControlRoomWidth * 0.5f - 2f || d.x > WingEast + 2f || d.y > 10f || d.y < -5f)
            return 0f;
        return Mathf.Clamp01((-d.z - WallInner) / GameRules.TunnelMusicFade);
    }

    // V0.7.5 : le point (monde) est dans la Control Room.
    public static bool InControlRoom(Vector3 world)
    {
        Vector3 d = world - WorldBuilder.HubCenter(1) - Vector3.up * Elevation;
        return d.z <= RoomNorth && d.z >= RoomSouth && Mathf.Abs(d.x) <= GameRules.ControlRoomWidth * 0.5f
            && d.y >= -1f && d.y <= GameRules.ControlRoomHeight + 1f;
    }

    public static void Build(Transform hub)
    {
        var root = new GameObject("ControlRoom").transform;
        root.SetParent(hub, false);
        root.localPosition = Vector3.up * Elevation;
        var colliders = new GameObject("Colliders").transform;
        colliders.SetParent(root, false);
        void Box(Vector3 center, Vector3 size)
        {
            var bc = colliders.gameObject.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        Material tunnel = GameArt.Lit("TunnelBeton", new Color(0.075f, 0.075f, 0.08f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.08f);
        Material black = GameArt.Lit("ControlNoir", new Color(0.018f, 0.018f, 0.02f), null, 0.25f);

        // Bouche du tunnel dans le mur du chapiteau : un pan de toile percé d'un trou rond (le pan du mur est retiré). Même
        // toile que le pan qu'il remplace (rouge, au sud) : depuis le chapiteau, rien ne le distingue des autres.
        // Mêmes dimensions qu'un pan du mur (32 pans, 8 cm de recouvrement), face intérieure alignée sur celle des autres, et la
        // toile étirée sur toute la face, comme sur les autres pans.
        float halfSeg = (2f * Mathf.PI * (WallInner + 0.15f) / 32f + 0.08f) * 0.5f;
        var mouth = new Mesh2();
        mouth.UvOf = p => new Vector2((halfSeg - p.x) / (halfSeg * 2f), (p.y + Elevation) / HubWallHeight);
        // V0.7.5 (Note 03) : seule la face côté chapiteau est en toile ; la face arrière (vue depuis le tunnel) est construite
        // plus bas, dans la couleur du tunnel.
        mouth.PlateWithTunnel(-WallInner, -halfSeg, halfSeg, -Elevation, HubWallHeight - Elevation);
        GameArt.MeshObject("BoucheTunnel", root, mouth.Build("BoucheTunnel"), GameArt.Lit("HubRed", new Color(0.72f, 0.08f, 0.1f), GameArt.Canvas(), 0.85f));
        Box(new Vector3(0f, (TunnelTop + HubWallHeight - Elevation) * 0.5f, -WallInner - 0.15f), new Vector3(halfSeg * 2f, HubWallHeight - Elevation - TunnelTop, 0.3f));
        // Sous l'ouverture, le mur reste plein jusqu'au sol du Hub.
        Box(new Vector3(0f, -Elevation * 0.5f, -WallInner - 0.15f), new Vector3(halfSeg * 2f, Elevation, 0.3f));

        // Tube, sol plat et collisions jusqu'à la Control Room.
        float z0 = -WallInner - 0.02f, z1 = RoomNorth - 0.05f;
        // Le béton s'arrête au ras du mur de la Control Room, derrière le joint.
        if (!BuildSegments(root, z0, RoomNorth + 0.02f))
        {
            var tube = new Mesh2();
            tube.Tube(TunnelAxis, TunnelRadius, z0, z1, 32);
            GameArt.MeshObject("Tunnel", root, tube.Build("Tunnel"), tunnel);
        }
        BuildDust(root, z0, z1);

        // V0.7.5 (Note 03) : jonction entre le tunnel et le chapiteau. La face arrière du pan percé et le bord du trou (sur
        // l'épaisseur du mur) étaient de la toile du chapiteau : deux bandes verticales rouges restaient visibles depuis le
        // tunnel, sur les côtés. Elles sont maintenant dans la couleur du tunnel.
        Material junction = tunnelMat != null ? tunnelMat : tunnel;
        var back = new Mesh2();
        back.PlateWithTunnel(-WallInner - 0.3f, -halfSeg, halfSeg, -Elevation, HubWallHeight - Elevation);
        GameArt.MeshObject("BoucheTunnelArriere", root, back.Build("BoucheTunnelArriere"), junction);
        var rim = new Mesh2();
        rim.Tube(TunnelAxis, TunnelRadius - 0.01f, -WallInner - 0.005f, -WallInner - 0.31f, 48);
        GameArt.MeshObject("JonctionTunnel", root, rim.Build("JonctionTunnel"), junction);
        // V0.7.7 (Note 01) : les pans voisins du mur du chapiteau (tournés de 11,25°) dépassent dans la bouche du tunnel : leur
        // tranche crème se voyait depuis le tunnel, à droite et à gauche. Deux surfaces dans la couleur du tunnel la recouvrent,
        // sur toute l'épaisseur du mur.
        float neighbourEdge = WallInner * Mathf.Sin(Mathf.PI / 16f) - halfSeg * Mathf.Cos(Mathf.PI / 16f) - 0.008f;
        foreach (float sx in new[] { -1f, 1f })
        {
            float x = sx * neighbourEdge, za = -WallInner + 0.004f, zb = -WallInner - 0.33f;
            var cheek = new Mesh2();
            cheek.Quad(new Vector3(x, -0.05f, za), new Vector3(x, -0.05f, zb), new Vector3(x, TunnelTop + 0.05f, zb), new Vector3(x, TunnelTop + 0.05f, za), 0.5f);
            GameArt.MeshObject(sx < 0f ? "JonctionGauche" : "JonctionDroite", root, cheek.Build("JonctionCote"), junction);
        }
        // V0.7.7 (Note 02) : le sol du tunnel est de la couleur du sol et des murs de la Control Room.
        var floor = new Mesh2();
        floor.Quad(new Vector3(-FloorHalf, 0.005f, z0), new Vector3(FloorHalf, 0.005f, z0), new Vector3(FloorHalf, 0.005f, z1), new Vector3(-FloorHalf, 0.005f, z1), 0.5f);
        var floorGo = GameArt.MeshObject("SolTunnel", root, floor.Build("SolTunnel"), black);
        floorGo.layer = TunnelFloorLayer;
        // Il touche aussi la sonde de reflets du chapiteau, qui lui renvoyait la toile chaude : pas de reflets de sonde (comme
        // le sol de la Control Room, hors de sa portée).
        floorGo.GetComponent<Renderer>().reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        float len = z0 - z1, mid = (z0 + z1) * 0.5f;
        // Sol du tunnel : un massif qui descend jusque sous le sol du Hub (sa face avant est le rebord sur lequel on saute).
        Box(new Vector3(0f, -(Elevation + 1f) * 0.5f, mid), new Vector3(FloorHalf * 2f + 1f, Elevation + 1f, len));
        // Caméra à la première personne dans le tube (pas dans la Control Room).
        TunnelZones.Register(root, root.TransformPoint(new Vector3(0f, TunnelAxis, z0)), root.TransformPoint(new Vector3(0f, TunnelAxis, z1)), TunnelRadius + 0.2f);
        Box(new Vector3(0f, TunnelTop + 0.15f, mid), new Vector3(FloorHalf * 2f + 1f, 0.3f, len));
        foreach (float s in new[] { -1f, 1f })
            Box(new Vector3(s * (FloorHalf + 0.15f), TunnelTop * 0.5f, mid), new Vector3(0.3f, TunnelTop, len));

        // Cloison de la porte (disque percé d'une ouverture rectangulaire) et sa porte.
        var plate = new Mesh2();
        // Contour en arc de cercle, un peu plus grand que le tube : il se perd dans le béton (avant : découpé en carrés de 2,5 cm, en
        // marches d'escalier). Un joint arrondi couvre la jonction, des deux côtés.
        foreach (float z in new[] { DoorZ, DoorZ - PlateThickness }) plate.DiscWithDoor(z, TunnelRadius + 0.08f, DoorWidth * 0.5f, DoorHeight);
        GameArt.MeshObject("CloisonPorte", root, plate.Build("CloisonPorte"), GameArt.Metal);
        TunnelSeal(root, DoorZ);
        TunnelSeal(root, DoorZ - PlateThickness);
        float side = (FloorHalf * 2f - DoorWidth) * 0.5f;
        foreach (float s in new[] { -1f, 1f })
            Box(new Vector3(s * (DoorWidth * 0.5f + side * 0.5f), TunnelTop * 0.5f, DoorZ), new Vector3(side, TunnelTop, PlateThickness));
        Box(new Vector3(0f, (DoorHeight + TunnelTop) * 0.5f, DoorZ), new Vector3(DoorWidth, TunnelTop - DoorHeight, PlateThickness));
        // Note 06 (V0.7) : encadrement noir au creux de l'ouverture, dans le plan de la porte (milieu de la cloison).
        DoorFrame.Inset(root, new Vector3(0f, 0f, DoorZ - PlateThickness * 0.5f), DoorWidth * 0.5f, DoorHeight, 0.1f, PlateThickness + 0.02f);
        // Au milieu de l'épaisseur de la cloison : ouverte, elle disparaît dedans.
        ControlDoor.Create(root, new Vector3(0f, DoorHeight * 0.5f, DoorZ - PlateThickness * 0.5f), new Vector3(DoorWidth, DoorHeight, DoorThickness));

        // La Control Room : boîte noire de 18 x 12 x 6 m (V0.7.8 ; avant : 24 x 16 m).
        float hw = GameRules.ControlRoomWidth * 0.5f, h = GameRules.ControlRoomHeight, n = RoomNorth, s0 = RoomSouth;
        var room = new Mesh2();
        room.Quad(new Vector3(-hw, 0f, s0), new Vector3(hw, 0f, s0), new Vector3(hw, 0f, n), new Vector3(-hw, 0f, n), 0.25f);   // sol
        room.Quad(new Vector3(-hw, h, n), new Vector3(hw, h, n), new Vector3(hw, h, s0), new Vector3(-hw, h, s0), 0.25f);       // plafond
        room.Quad(new Vector3(-hw, 0f, s0), new Vector3(-hw, h, s0), new Vector3(hw, h, s0), new Vector3(hw, 0f, s0), 0.25f);   // sud
        // Est : percé de la porte du Vestiaire (V0.7.4).
        room.PlateWithHole(new Vector3(hw, 0f, VestiaireZ), Vector3.forward, Vector3.up, s0 - VestiaireZ, n - VestiaireZ, 0f, h,
            (x, y) => Mathf.Abs(x) < DoorWidth * 0.5f && y < DoorHeight, 0.05f, 0f, 1.2f, 2.5f);
        room.Quad(new Vector3(-hw, 0f, n), new Vector3(-hw, h, n), new Vector3(-hw, h, s0), new Vector3(-hw, 0f, s0), 0.25f);   // ouest
        // Nord : percé là où arrive le tunnel.
        room.PlateWithTunnel(n, -hw, hw, 0f, h);
        GameArt.MeshObject("ControlRoom", root, room.Build("ControlRoom"), black);
        TunnelSeal(root, n - 0.03f);
        float cz = (n + s0) * 0.5f, L = n - s0;
        Box(new Vector3(0f, -0.5f, cz), new Vector3(hw * 2f + 1f, 1f, L + 1f));
        Box(new Vector3(0f, h + 0.5f, cz), new Vector3(hw * 2f + 1f, 1f, L + 1f));
        Box(new Vector3(0f, h * 0.5f, s0 - 0.5f), new Vector3(hw * 2f + 1f, h, 1f));
        // Ouest plein ; est percé de la porte du Vestiaire (mur de 0,3 m entre la salle et le Vestiaire).
        Box(new Vector3(-(hw + 0.5f), h * 0.5f, cz), new Vector3(1f, h, L + 1f));
        float doorN = VestiaireZ + DoorWidth * 0.5f, doorS = VestiaireZ - DoorWidth * 0.5f;
        Box(new Vector3(hw + 0.15f, h * 0.5f, (n + 0.5f + doorN) * 0.5f), new Vector3(0.3f, h, n + 0.5f - doorN));
        Box(new Vector3(hw + 0.15f, h * 0.5f, (doorS + s0 - 0.5f) * 0.5f), new Vector3(0.3f, h, doorS - s0 + 0.5f));
        Box(new Vector3(hw + 0.15f, (DoorHeight + h) * 0.5f, VestiaireZ), new Vector3(0.3f, h - DoorHeight, DoorWidth));
        foreach (float sx in new[] { -1f, 1f })
        {
            // Mur nord, de part et d'autre du tunnel, et au-dessus.
            float inner = FloorHalf + 0.3f;
            Box(new Vector3(sx * (inner + (hw - inner) * 0.5f), h * 0.5f, n + 0.5f), new Vector3(hw - inner, h, 1f));
        }
        Box(new Vector3(0f, (TunnelTop + h) * 0.5f, n + 0.5f), new Vector3((FloorHalf + 0.3f) * 2f, h - TunnelTop, 1f));

        // Enseigne "Control Room" sur le mur du fond, face à l'entrée (néon Meshy si présent, sinon texte).
        // V0.7.5 : remontée (avant : 3,6 m) pour laisser place, dessous, au grand écran.
        Sign(root, new Vector3(0f, 4.5f, s0 + 0.02f));
        // V0.7.5 : grand écran, câble, promontoire et tableau de bord.
        ControlScreen.Build(root, s0, hw);

        // V0.7.7 (Note 04) : deux néons muraux, à la même hauteur (1,2 m au-dessus des portes) : au-dessus du passage vers le
        // Tunnel Caché (mur nord) et au-dessus de la porte du Vestiaire (mur est).
        WallNeon(root, new Vector3(0f, DoorHeight + 1.2f, n), Vector3.back);
        WallNeon(root, new Vector3(hw, DoorHeight + 1.2f, VestiaireZ), Vector3.left);
        // V0.7.7 (Note 07) : la Tête-De-Cloche inanimée, assise contre le mur ouest (en face du Vestiaire).
        // V0.8.3 (Note 04) : à sa place, Baba Yaga allongée au sol, la tête penchée sur le côté (repli : la Tête-De-Cloche assise).
        if (!LyingBaba.Build(root, new Vector3(-hw, 0f, VestiaireZ), Vector3.right, Box))
            SeatedTete.Build(root, new Vector3(-hw, 0f, VestiaireZ), Vector3.right, Box);
        // V0.7.7 : un second jeu de casiers, contre le mur ouest, au nord de la Tête-De-Cloche (sous un bloc de ventilation).
        // V0.7.8 : salle réduite à 12 x 18 m : casiers entre le moteur-pompe et la Tête-De-Cloche.
        Lockers.Build(root, new Vector3(-hw + Lockers.Depth + 0.02f, 0f, ControlDecor.WestLockersZ(n)), Vector3.right, Box, 1);
        // V0.7.7 (Note 09) : tuyauteries, vannes, conduits d'aération et moteurs sur les murs.
        ControlDecor.Build(root, hw, n, s0, h, VestiaireZ, TunnelRadius, Box);
        // V0.7.25 (Note 05) : deux groupes de 4 tuyaux, du sol au plafond.
        ControlRoomPipes(root, hw, s0, n - s0, h, Box);

        BuildVestiaire(root, Box);
    }

    // Néon mural : réglette horizontale plaquée au mur, son tube et sa lumière, tournée vers 'inward'.
    static void WallNeon(Transform parent, Vector3 wallPoint, Vector3 inward)
    {
        var holder = new GameObject("NeonMural").transform;
        holder.SetParent(parent, false);
        holder.localPosition = wallPoint;
        holder.localRotation = Quaternion.LookRotation(inward);
        Material housing = GameArt.Lit("RegletteNeon", new Color(0.75f, 0.76f, 0.74f), null, 0.4f);
        Material tube = GameArt.Emissive("TubeNeon", Color.white, new Color(1.5f, 1.6f, 1.65f));
        Deco(holder, new Vector3(0f, 0f, 0.035f), new Vector3(1.3f, 0.12f, 0.07f), housing);
        var t = Deco(holder, new Vector3(0f, -0.015f, 0.09f), new Vector3(0.045f, 0.6f, 0.045f), tube, PrimitiveType.Cylinder);
        t.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var light = new GameObject("Neon").AddComponent<Light>();
        light.transform.SetParent(holder, false);
        light.transform.localPosition = new Vector3(0f, -0.15f, 0.45f);
        light.type = LightType.Point;
        light.color = new Color(0.9f, 0.96f, 1f);
        light.range = 7f;
        light.intensity = 1.4f;
        light.shadows = LightShadows.None;
    }

    // ---------- Le Vestiaire, l'Ascenseur et le Bureau L.I.V. (V0.7.4, chapitre 15.3) ----------
    // Vu depuis le Hub de départ (schéma du GDD) : le Vestiaire part vers la gauche de la Control Room (vers l'est), l'Ascenseur
    // s'ouvre sur son flanc nord (côté Hub), le Bureau L.I.V. est au bout, en face de la porte du Vestiaire.
    // V0.7.25 (17.3) : 3,5 m de haut, 5 m de large, 12 m de long (avant : 3 m et 3,6 m).
    const float VestLength = 12f, VestWidth = 5f, VestHeight = 3.5f;
    const float LiftOpening = 1.2f, LiftWidth = 2f, LiftDepth = 2f, LiftHeight = 2.4f, LiftDoorHeight = 2.2f;
    const float OfficeLength = 6f, OfficeWidth = 6f, OfficeDoorWidth = 1f, OfficeDoorHeight = 2.15f;
    static float VestiaireZ => (RoomNorth + RoomSouth) * 0.5f - 2f;
    static float VestWest => GameRules.ControlRoomWidth * 0.5f + 0.3f;
    static float VestEast => VestWest + VestLength;
    static float WingEast => VestEast + 0.3f + OfficeLength;
    static float LiftX => VestEast - 3f;

    static void BuildVestiaire(Transform root, System.Action<Vector3, Vector3> box)
    {
        var wing = new GameObject("Vestiaire").transform;
        wing.SetParent(root, false);
        Material wallMat = GameArt.Lit("VestiaireMur", new Color(0.4f, 0.46f, 0.42f), GameArt.Noise("concrete", 128, 0.8f, 0.25f, 23), 0.15f);
        // V0.7.25 (Note 06) : sol de la même couleur que celui de la Control Room.
        Material floorMat = GameArt.Lit("ControlNoir", new Color(0.018f, 0.018f, 0.02f), null, 0.25f);
        Material ceilMat = GameArt.Lit("VestiairePlafond", new Color(0.33f, 0.33f, 0.32f), GameArt.Noise("concrete", 128, 0.8f, 0.2f, 7), 0.05f);
        float z = VestiaireZ, hw = VestWidth * 0.5f, x0 = VestWest, x1 = VestEast, h = VestHeight;
        float zn = z + hw, zs = z - hw;

        // Porte venant de la Control Room : même modèle que celle du tunnel, au milieu du mur de 0,3 m (Carte Magnétique 2).
        var entry = new GameObject("PorteVestiaire").transform;
        entry.SetParent(wing, false);
        entry.localPosition = new Vector3(x0 - 0.15f, 0f, z);
        entry.localRotation = Quaternion.Euler(0f, -90f, 0f);
        DoorFrame.Inset(entry, Vector3.zero, DoorWidth * 0.5f, DoorHeight, 0.1f, 0.32f);
        ControlDoor.Create(entry, new Vector3(0f, DoorHeight * 0.5f, 0f), new Vector3(DoorWidth, DoorHeight, DoorThickness), 2);

        // ----- Couloir -----
        var floor = new Mesh2();
        floor.Quad(new Vector3(x0, 0f, zs), new Vector3(x1, 0f, zs), new Vector3(x1, 0f, zn), new Vector3(x0, 0f, zn), 0.5f);
        var ceil = new Mesh2();
        ceil.Quad(new Vector3(x0, h, zn), new Vector3(x1, h, zn), new Vector3(x1, h, zs), new Vector3(x0, h, zs), 0.5f);
        var walls = new Mesh2();
        walls.PlateWithHole(new Vector3(x0, 0f, z), Vector3.forward, Vector3.up, -hw, hw, 0f, h,
            (x, y) => Mathf.Abs(x) < DoorWidth * 0.5f && y < DoorHeight, 0.05f, 0f, 1.2f, 2.5f);
        walls.Quad(new Vector3(x0, 0f, zs), new Vector3(x1, 0f, zs), new Vector3(x1, h, zs), new Vector3(x0, h, zs), 0.5f);
        walls.PlateWithHole(new Vector3(LiftX, 0f, zn), Vector3.right, Vector3.up, x0 - LiftX, x1 - LiftX, 0f, h,
            (x, y) => Mathf.Abs(x) < LiftOpening * 0.5f && y < LiftDoorHeight, 0.05f, 0f, 1.4f, 2.5f);
        walls.PlateWithHole(new Vector3(x1, 0f, z), Vector3.forward, Vector3.up, -hw, hw, 0f, h,
            (x, y) => Mathf.Abs(x) < OfficeDoorWidth * 0.5f && y < OfficeDoorHeight, 0.05f, 0f, 1f, 2.5f);
        GameArt.MeshObject("SolVestiaire", wing, floor.Build("SolVestiaire"), floorMat);
        GameArt.MeshObject("PlafondVestiaire", wing, ceil.Build("PlafondVestiaire"), ceilMat);
        GameArt.MeshObject("MursVestiaire", wing, walls.Build("MursVestiaire"), wallMat);
        float cx = (x0 + x1) * 0.5f;
        box(new Vector3(cx, -0.5f, z), new Vector3(VestLength + 0.6f, 1f, VestWidth + 0.6f));
        box(new Vector3(cx, h + 0.5f, z), new Vector3(VestLength + 0.6f, 1f, VestWidth + 0.6f));
        box(new Vector3(cx, h * 0.5f, zs - 0.15f), new Vector3(VestLength, h, 0.3f));
        // Nord, autour de l'Ascenseur ; est, autour de la porte du Bureau.
        float la = LiftX - LiftOpening * 0.5f, lb = LiftX + LiftOpening * 0.5f;
        box(new Vector3((x0 + la) * 0.5f, h * 0.5f, zn + 0.15f), new Vector3(la - x0, h, 0.3f));
        box(new Vector3((lb + x1) * 0.5f, h * 0.5f, zn + 0.15f), new Vector3(x1 - lb, h, 0.3f));
        box(new Vector3(LiftX, (LiftDoorHeight + h) * 0.5f, zn + 0.15f), new Vector3(LiftOpening, h - LiftDoorHeight, 0.3f));
        float da = z - OfficeDoorWidth * 0.5f, db = z + OfficeDoorWidth * 0.5f;
        box(new Vector3(x1 + 0.15f, h * 0.5f, (zs + da) * 0.5f), new Vector3(0.3f, h, da - zs));
        box(new Vector3(x1 + 0.15f, h * 0.5f, (db + zn) * 0.5f), new Vector3(0.3f, h, zn - db));
        box(new Vector3(x1 + 0.15f, (OfficeDoorHeight + h) * 0.5f, z), new Vector3(0.3f, h - OfficeDoorHeight, OfficeDoorWidth));

        // Trois néons au plafond, sur la longueur.
        // V0.7.26 (Note 09) : éteints, ils clignotent par moments (DeadNeon).
        for (int k = 0; k < 3; k++) DeadNeon.Add(Neon(wing, new Vector3(x0 + VestLength * (0.2f + 0.3f * k), h, z), 6.5f, 1.5f));

        // V0.7.25 (Note 06) : penderies et cintres (Meshy) où pendent les costumes vides des skins (avant : tringle et blouses).
        if (!BuildRacks(wing, x0, x1, zs, box)) BuildWardrobe(wing, x0 + 0.8f, x1 - 0.8f, zs + 0.38f);
        // V0.7.7 (Note 08) : casiers en métal contre le mur nord, entre la porte et l'Ascenseur.
        Lockers.Build(wing, new Vector3(x0 + 2.4f, 0f, zn - Lockers.Depth - 0.02f), Vector3.back, box);
        BuildLift(wing, box, zn, LiftX, LiftBox.Vestiaire);
        // V0.7.25 (Note 06) : plinthes, tuyaux au plafond, taches sur les murs, vieux bancs.
        DressVestiaire(wing, x0, x1, z, hw, h, la, lb, box);
        BuildOffice(wing, box);
        // V0.8.2 (17.3) : le Bureau SYM, à l'écart (on y tombe depuis la boîte de Rasput du Hub 0 ; son ascenseur mène à celui du Vestiaire).
        BuildSymOffice(root, box);
    }

    // Tube de néon blanc froid sous sa réglette, et sa lumière.
    static (Light light, Renderer tube) Neon(Transform parent, Vector3 ceilingPoint, float range, float intensity)
    {
        Material housing = GameArt.Lit("RegletteNeon", new Color(0.75f, 0.76f, 0.74f), null, 0.4f);
        Material tube = GameArt.Emissive("TubeNeon", Color.white, new Color(1.5f, 1.6f, 1.65f));
        Deco(parent, ceilingPoint + Vector3.down * 0.04f, new Vector3(1.3f, 0.06f, 0.18f), housing);
        var t = Deco(parent, ceilingPoint + Vector3.down * 0.1f, new Vector3(0.045f, 0.6f, 0.045f), tube, PrimitiveType.Cylinder);
        t.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var light = new GameObject("Neon").AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.localPosition = ceilingPoint + Vector3.down * 0.3f;
        light.type = LightType.Point;
        light.color = new Color(0.9f, 0.96f, 1f);
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        return (light, t.GetComponent<Renderer>());
    }

    // Penderie sur la longueur du couloir : une tringle, ses supports, des cintres (quelques-uns de travers, d'autres manquent)
    // et trois blouses de laboratoire abandonnées.
    static void BuildWardrobe(Transform parent, float xa, float xb, float zRail)
    {
        var holder = new GameObject("Penderie").transform;
        holder.SetParent(parent, false);
        Material chrome = GameArt.Lit("Tringle", new Color(0.62f, 0.63f, 0.64f), null, 0.85f);
        Material wire = GameArt.Lit("Cintre", new Color(0.5f, 0.5f, 0.52f), null, 0.7f);
        Material coat = GameArt.Lit("Blouse", new Color(0.82f, 0.82f, 0.78f), GameArt.Noise("concrete", 128, 0.9f, 0.1f, 41), 0.1f);
        const float railY = 1.8f;
        var rail = Deco(holder, new Vector3((xa + xb) * 0.5f, railY, zRail), new Vector3(0.03f, (xb - xa) * 0.5f, 0.03f), chrome, PrimitiveType.Cylinder);
        rail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        for (float x = xa; x <= xb + 0.01f; x += (xb - xa) / 4f)
            Deco(holder, new Vector3(x, railY + 0.02f, zRail - 0.19f), new Vector3(0.03f, 0.03f, 0.4f), chrome);
        var rnd = new System.Random(1980);
        int index = 0;
        for (float x = xa + 0.25f; x < xb - 0.15f; x += 0.24f, index++)
        {
            if (rnd.NextDouble() < 0.18) continue;
            var hanger = new GameObject("Cintre").transform;
            hanger.SetParent(holder, false);
            hanger.localPosition = new Vector3(x, railY, zRail);
            hanger.localRotation = Quaternion.Euler((float)(rnd.NextDouble() * 10 - 5), 0f, (float)(rnd.NextDouble() * 14 - 7));
            // Crochet sur la tringle, épaules en triangle, barre du bas.
            Deco(hanger, new Vector3(0f, -0.04f, 0f), new Vector3(0.008f, 0.08f, 0.008f), wire);
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = Deco(hanger, new Vector3(0f, -0.13f, s * 0.1f), new Vector3(0.008f, 0.009f, 0.22f), wire);
                arm.transform.localRotation = Quaternion.Euler(s * 22f, 0f, 0f);
            }
            Deco(hanger, new Vector3(0f, -0.17f, 0f), new Vector3(0.008f, 0.008f, 0.4f), wire);
            if (index % 9 == 4)
            {
                var c = Deco(hanger, new Vector3(0f, -0.62f, 0f), new Vector3(0.07f, 0.92f, 0.46f), coat);
                c.transform.localRotation = Quaternion.Euler(0f, (float)(rnd.NextDouble() * 16 - 8), 0f);
            }
        }
    }

    // V0.7.26 : l'Ascenseur et le Bureau L.I.V. sont construits dans ControlWing726.cs.

    // Élément de décor sans collision ni ombre portée.
    static GameObject Deco(Transform parent, Vector3 pos, Vector3 size, Material mat, PrimitiveType type = PrimitiveType.Cube)
    {
        var go = GameArt.Prim(type, parent, pos, size, mat);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }


    // Segments Meshy (anneau de béton, axe Z, rayon intérieur ~0,77 m pour 1,4 m de long) mis à l'échelle du tube (rayon
    // intérieur 1,5 m) et alignés bout à bout de z0 à z1. Assombris : le tunnel reste noir et obscur.
    const float SegmentInnerRadius = 0.77f, SegmentLength = 1.4f;

    // Matériau des segments de béton (pour la jonction avec le chapiteau, V0.7.5).
    static Material tunnelMat;

    static bool BuildSegments(Transform root, float z0, float z1)
    {
        var prefab = Resources.Load<GameObject>("Art/TunnelBeton");
        if (prefab == null) return false;
        float scale = TunnelRadius / SegmentInnerRadius;
        float length = z0 - z1;
        int count = Mathf.Max(1, Mathf.RoundToInt(length / (SegmentLength * scale)));
        float stretch = length / (count * SegmentLength * scale);
        var holder = new GameObject("Tunnel").transform;
        holder.SetParent(root, false);
        Material dark = null;
        tunnelMat = null;
        for (int k = 0; k < count; k++)
        {
            var seg = Object.Instantiate(prefab, holder);
            seg.name = "Segment" + (k + 1);
            foreach (var c in seg.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            seg.transform.localRotation = prefab.transform.localRotation * Quaternion.Euler(0f, 0f, k * 37f);
            seg.transform.localScale = Vector3.Scale(prefab.transform.localScale, new Vector3(scale, scale, scale * stretch));
            seg.transform.localPosition = new Vector3(0f, TunnelAxis, z0 - (k + 0.5f) * length / count);
            foreach (var r in seg.GetComponentsInChildren<Renderer>())
            {
                if (dark == null)
                {
                    dark = new Material(r.sharedMaterial) { name = "TunnelBetonSombre", color = new Color(0.22f, 0.22f, 0.24f) };
                    if (dark.HasProperty("_Glossiness")) dark.SetFloat("_Glossiness", 0.08f);
                }
                r.sharedMaterial = dark;
                tunnelMat = dark;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        return true;
    }

    // Pellicules de poussière qui tombent lentement du haut du tube, sur toute sa longueur.
    static void BuildDust(Transform root, float z0, float z1)
    {
        var go = new GameObject("Poussiere");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, TunnelTop - 0.25f, (z0 + z1) * 0.5f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.022f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.4f, 0.39f, 0.37f, 0.35f), new Color(0.58f, 0.56f, 0.53f, 0.5f));
        main.gravityModifier = 0.012f;
        main.maxParticles = 220;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var emission = ps.emission;
        emission.rateOverTime = 26f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(FloorHalf * 1.6f, 0.2f, Mathf.Abs(z0 - z1));
        // Elles flottent et virevoltent un peu en tombant.
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.08f;
        noise.frequency = 0.4f;
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GameArt.Spark;
        ps.Play();
    }

    // Enseigne : le mot "Control" (Meshy, Resources/Art/Decor/EnseigneControlRoom) ; à défaut, un texte au néon.
    static void Sign(Transform parent, Vector3 center)
    {
        var shape = Resources.Load<Mesh>("Art/Decor/EnseigneControlRoom");
        // V0.7 : le modèle "Control Room" brille d'une lueur blanche (émission forte et halo lumineux sur le mur).
        Material neon = GameArt.Emissive("NeonBlancVif", Color.white, new Color(1.6f, 1.6f, 1.7f));
        var holder = new GameObject("EnseigneControlRoom").transform;
        holder.SetParent(parent, false);
        holder.localPosition = center;
        // L'enseigne regarde vers le nord (vers l'entrée).
        holder.localRotation = Quaternion.Euler(0f, 180f, 0f);
        if (shape != null)
        {
            float scale = 7f / Mathf.Max(0.01f, shape.bounds.size.x);
            var go = GameArt.MeshObject("Control Room", holder, shape, neon);
            go.transform.localScale = Vector3.one * scale;
            go.transform.localPosition = new Vector3(0f, -scale * 0.5f, -shape.bounds.max.z * scale - 0.01f);
            // V0.7.8 : salle réduite, la caméra à la troisième personne venait se coller au mur sud, dans les lettres : la
            // boîte de l'enseigne l'arrête devant (hors de portée des joueurs, à 4,5 m de haut).
            go.AddComponent<BoxCollider>();
        }
        else
        {
            var text = GameArt.CreateText(holder, "Control Room", new Vector3(0f, 0f, -0.03f), 0.38f, new Color(0.9f, 0.92f, 0.95f));
            text.text = "Control Room";
            text.fontStyle = FontStyle.Bold;
        }
        var light = new GameObject("HaloEnseigne").AddComponent<Light>();
        light.transform.SetParent(holder, false);
        light.transform.localPosition = new Vector3(0f, 0f, -1.2f);
        light.type = LightType.Point;
        light.color = new Color(0.9f, 0.93f, 1f);
        light.intensity = 2.4f;
        light.range = 11f;
        light.shadows = LightShadows.None;
    }

    // Joint arrondi en métal sombre, tout autour du tube (jusque sous le sol), centré sur le plan 'z' : il couvre la jonction entre le
    // béton, dont le rayon intérieur varie de 1,33 à 1,54 m, et une cloison ou un mur.
    const float SealInner = 1.335f, SealOuter = 1.6f, SealHalfDepth = 0.06f;

    static void TunnelSeal(Transform root, float z)
    {
        const int Steps = 96, Sides = 14;
        float major = (SealInner + SealOuter) * 0.5f, half = (SealOuter - SealInner) * 0.5f;
        // De part et d'autre du sol plat : l'arc s'arrête un peu dessous.
        float start = -Mathf.Asin((TunnelAxis + 0.05f) / SealInner), end = Mathf.PI - start;
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        for (int i = 0; i <= Steps; i++)
        {
            float a = Mathf.Lerp(start, end, (float)i / Steps);
            for (int k = 0; k < Sides; k++)
            {
                float b = k * Mathf.PI * 2f / Sides, r = major + Mathf.Cos(b) * half;
                v.Add(new Vector3(Mathf.Cos(a) * r, TunnelAxis + Mathf.Sin(a) * r, z + Mathf.Sin(b) * SealHalfDepth));
                uv.Add(new Vector2(a * major, (float)k / Sides));
                if (i == Steps) continue;
                int p = i * Sides + k, q = i * Sides + (k + 1) % Sides;
                t.AddRange(new[] { p, p + Sides, q, q, p + Sides, q + Sides });
            }
        }
        var mesh = new Mesh { name = "JointTunnel" };
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = GameArt.MeshObject("JointTunnel", root, mesh, GameArt.Lit("JointTunnel", new Color(0.07f, 0.07f, 0.075f), null, 0.35f));
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Petit constructeur de maillage (faces visibles des deux côtés : tube, cloisons et salle se voient de partout).
    class Mesh2
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();
        // Coordonnées de texture imposées (sinon : à l'échelle du monde).
        public System.Func<Vector3, Vector2> UvOf;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float texScale)
        {
            Vector3 u = (b - a).normalized, w = (d - a).normalized;
            var q = new[] { a, b, c, d };
            var quv = new Vector2[4];
            for (int k = 0; k < 4; k++) quv[k] = UvOf != null ? UvOf(q[k]) : new Vector2(Vector3.Dot(q[k], u), Vector3.Dot(q[k], w)) * texScale;
            TwoSided(q, quv);
        }

        // Les deux faces ont chacune leurs sommets : une normale par face (sinon elles s'annulent et l'éclairage est faux).
        void TwoSided(Vector3[] q, Vector2[] quv)
        {
            int i = v.Count;
            v.AddRange(q); uv.AddRange(quv);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            int j = v.Count;
            v.AddRange(q); uv.AddRange(quv);
            t.AddRange(new[] { j, j + 2, j + 1, j, j + 3, j + 2 });
        }

        // Tube horizontal le long de -Z (de z0 à z1), axe à la hauteur 'axis'.
        public void Tube(float axis, float radius, float z0, float z1, int sides)
        {
            float perimeter = 2f * Mathf.PI * radius;
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, axis + Mathf.Sin(a0) * radius, 0f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, axis + Mathf.Sin(a1) * radius, 0f);
                float u0 = perimeter * k / sides * 0.5f, u1 = perimeter * (k + 1) / sides * 0.5f;
                TwoSided(new[] { p0 + Vector3.forward * z0, p1 + Vector3.forward * z0, p1 + Vector3.forward * z1, p0 + Vector3.forward * z1 },
                    new[] { new Vector2(u0, z0 * 0.5f), new Vector2(u1, z0 * 0.5f), new Vector2(u1, z1 * 0.5f), new Vector2(u0, z1 * 0.5f) });
            }
        }

        // Plaque dans le plan (origin, right, up) sur [x0, x1] x [y0, y1], percée là où 'hole' est vrai (cellules de 'cell' m).
        // 'thickness' > 0 : une seconde face décalée vers -Z. Hors du rectangle [-fineX, fineX] x [0, fineY] (s'il est donné),
        // la plaque est faite de grands panneaux (la zone fine entoure le trou).
        public void PlateWithHole(Vector3 origin, Vector3 right, Vector3 up, float x0, float x1, float y0, float y1,
            System.Func<float, float, bool> hole, float cell, float thickness, float fineX = 0f, float fineY = 0f)
        {
            Vector3 P(float x, float y, float dz) => origin + right * x + up * y + Vector3.back * dz;
            void Panel(float ax, float bx, float ay, float by)
            {
                if (bx - ax < 1e-4f || by - ay < 1e-4f) return;
                Quad(P(ax, ay, 0f), P(bx, ay, 0f), P(bx, by, 0f), P(ax, by, 0f), 0.25f);
                if (thickness > 0f) Quad(P(ax, ay, thickness), P(bx, ay, thickness), P(bx, by, thickness), P(ax, by, thickness), 0.25f);
            }
            if (fineX > 0f)
            {
                Panel(x0, -fineX, y0, y1);
                Panel(fineX, x1, y0, y1);
                Panel(-fineX, fineX, fineY, y1);
                x0 = -fineX; x1 = fineX; y1 = fineY;
            }
            int nx = Mathf.CeilToInt((x1 - x0) / cell), ny = Mathf.CeilToInt((y1 - y0) / cell);
            for (int j = 0; j < ny; j++)
            {
                // Suites de cellules pleines d'une même rangée : un seul panneau.
                int i = 0;
                while (i < nx)
                {
                    float cy = y0 + (j + 0.5f) * cell;
                    if (hole(x0 + (i + 0.5f) * cell, cy)) { i++; continue; }
                    int start = i;
                    while (i < nx && !hole(x0 + (i + 0.5f) * cell, cy)) i++;
                    Panel(x0 + start * cell, Mathf.Min(x1, x0 + i * cell), y0 + j * cell, Mathf.Min(y1, y0 + (j + 1) * cell));
                }
            }
        }

        // Découpe en arc de cercle du tube : abscisses des colonnes (serrées vers les bords), avec celles de 'extra' en plus.
        const int ArcSteps = 96;
        static List<float> ArcColumns(float radius, params float[] extra)
        {
            var xs = new List<float>(extra);
            for (int k = 0; k <= ArcSteps; k++) xs.Add(-Mathf.Cos(k * Mathf.PI / ArcSteps) * radius);
            xs.Sort();
            return xs;
        }

        static float ArcHalf(float x, float radius) => Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));

        // Pan vertical (plan z) entre deux abscisses, de hauteurs différentes de chaque côté.
        void Column(float z, float xa, float xb, float lowA, float lowB, float highA, float highB)
        {
            if (xb - xa < 1e-5f || highA - lowA < 1e-4f && highB - lowB < 1e-4f) return;
            var q = new[] { new Vector3(xa, lowA, z), new Vector3(xb, lowB, z), new Vector3(xb, highB, z), new Vector3(xa, highA, z) };
            var quv = new Vector2[4];
            for (int k = 0; k < 4; k++) quv[k] = UvOf != null ? UvOf(q[k]) : new Vector2(q[k].x, q[k].y) * 0.25f;
            TwoSided(q, quv);
        }

        // Plaque (plan z) sur [x0, x1] x [y0, y1], percée de la section du tunnel (cercle coupé par le sol plat, y = 0).
        public void PlateWithTunnel(float z, float x0, float x1, float y0, float y1)
        {
            const float R = TunnelRadius;
            Column(z, x0, -R, y0, y0, y1, y1);
            Column(z, R, x1, y0, y0, y1, y1);
            var xs = ArcColumns(R, -FloorHalf, FloorHalf);
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i], b = xs[i + 1], ha = ArcHalf(a, R), hb = ArcHalf(b, R);
                Column(z, a, b, TunnelAxis + ha, TunnelAxis + hb, y1, y1);
                Column(z, a, b, y0, y0, Mathf.Max(0f, TunnelAxis - ha), Mathf.Max(0f, TunnelAxis - hb));
            }
        }

        // Disque (plan z) posé sur le sol, percé d'une porte.
        public void DiscWithDoor(float z, float radius, float doorHalf, float doorHeight)
        {
            float foot = ArcHalf(TunnelAxis, radius);
            var xs = ArcColumns(radius, -foot, foot, -doorHalf, doorHalf);
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i], b = xs[i + 1], ha = ArcHalf(a, radius), hb = ArcHalf(b, radius);
                bool door = Mathf.Abs((a + b) * 0.5f) < doorHalf;
                Column(z, a, b, door ? doorHeight : Mathf.Max(0f, TunnelAxis - ha), door ? doorHeight : Mathf.Max(0f, TunnelAxis - hb), TunnelAxis + ha, TunnelAxis + hb);
            }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}

// Porte métallique de laboratoire secret (bandes de danger jaunes et noires, lecteur de badge). Visée avec la Carte
// Magnétique 1 sélectionnée, elle devient un objet interactif (contour) : un clic l'ouvre et consomme la carte.
// V0.7.4 : porte 1 (tunnel, Carte Magnétique 1) ou porte 2 (Vestiaire, Carte Magnétique 2).
public class ControlDoor : Interactable
{
    static readonly ControlDoor[] doors = new ControlDoor[3];
    public static ControlDoor Get(int index) => index >= 1 && index < doors.Length ? doors[index] : null;
    public int Index { get; private set; } = 1;
    public bool Open { get; private set; }
    ItemType Card => Index == 2 ? ItemType.CarteMagnetique2 : ItemType.CarteMagnetique1;

    Transform slab;
    Renderer led;
    Vector3 closedPos, openPos;
    float progress;

    public static ControlDoor Create(Transform parent, Vector3 center, Vector3 size, int index = 1)
    {
        var go = new GameObject("PorteLaboratoire");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        var door = go.AddComponent<ControlDoor>();
        door.Index = index;
        door.slab = new GameObject("Battant").transform;
        door.slab.SetParent(go.transform, false);
        Material steel = GameArt.Lit("PorteLabo", new Color(0.42f, 0.44f, 0.46f), GameArt.Noise("concrete", 128, 0.85f, 0.15f, 5), 0.7f);
        steel.SetFloat("_Metallic", 0.75f);
        Material yellow = GameArt.Lit("DangerJaune", new Color(0.95f, 0.75f, 0.1f), null, 0.4f);
        Material dark = GameArt.Lit("DangerNoir", new Color(0.04f, 0.04f, 0.04f), null, 0.4f);
        // V0.7.2 : même modèle que la porte de la Neutral Room (porte blindée Meshy), ajusté à l'ouverture ; à défaut, une
        // porte de laboratoire en primitives.
        var blinded = GameArt.SpawnModel("PorteBlindee", door.slab, size.y);
        if (blinded != null)
        {
            Bounds b = GameArt.LocalBounds(blinded.transform);
            blinded.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, b.size.x), 1f, size.z * 1.6f / Mathf.Max(0.01f, b.size.z));
            b = GameArt.LocalBounds(blinded.transform);
            blinded.transform.localPosition = new Vector3(-b.center.x, -size.y * 0.5f - b.min.y, -b.center.z);
            foreach (var r in blinded.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            Prim(door.slab, Vector3.zero, size, steel);
            // Bandes de danger en bas, des deux côtés.
            for (int k = 0; k < 6; k++)
            {
                float x = -size.x * 0.5f + (k + 0.5f) * size.x / 6f;
                foreach (float s in new[] { -1f, 1f })
                {
                    var stripe = Prim(door.slab, new Vector3(x, -size.y * 0.5f + 0.18f, s * (size.z * 0.5f + 0.004f)), new Vector3(size.x / 6f, 0.3f, 0.006f), k % 2 == 0 ? yellow : dark);
                    stripe.transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
                }
            }
            // Hublot sombre en haut, et poignée.
            foreach (float s in new[] { -1f, 1f })
                Prim(door.slab, new Vector3(0f, size.y * 0.25f, s * (size.z * 0.5f + 0.004f)), new Vector3(0.45f, 0.3f, 0.006f), GameArt.WindowDark);
            Prim(door.slab, new Vector3(-size.x * 0.38f, 0f, size.z * 0.5f + 0.03f), new Vector3(0.04f, 0.35f, 0.04f), GameArt.Metal);
        }
        // Lecteur de badge, à droite de l'ouverture (côté Hub), avec son voyant.
        // V0.7.7 (Note 06) : boîtier en métal plus réaliste (Meshy, Resources/Art/Decor/LecteurCarte ; à défaut en primitives :
        // boîtier vissé, fente, plaque) ; son voyant (une led) luit faiblement en rouge, puis en vert, de la même intensité,
        // quand la porte s'ouvre.
        door.BuildReader(go.transform, new Vector3(size.x * 0.5f + 0.2f, 0.15f, size.z * 0.5f + 0.1f), dark);
        door.closedPos = Vector3.zero;
        // Elle coulisse dans la paroi.
        door.openPos = Vector3.right * (size.x + 0.05f);
        var col = go.AddComponent<BoxCollider>();
        col.size = size;
        doors[index] = door;
        door.SetOpen(GameSession.SecretDoorOpen(index), false);
        return door;
    }

    static GameObject Prim(Transform parent, Vector3 pos, Vector3 size, Material mat, PrimitiveType type = PrimitiveType.Cube)
    {
        var go = GameArt.Prim(type, parent, pos, size, mat);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    Light ledGlow;
    static readonly Color LedRed = new Color(1f, 0.12f, 0.08f), LedGreen = new Color(0.15f, 1f, 0.25f);
    const float LedLight = 0.35f;

    // Boîtier (centre 'at', face vers +Z local) et sa led, en haut.
    void BuildReader(Transform parent, Vector3 at, Material dark)
    {
        const float W = 0.13f, H = 0.2f, D = 0.05f;
        var reader = new GameObject("LecteurCarte").transform;
        reader.SetParent(parent, false);
        reader.localPosition = at;
        Vector3 ledPos = new Vector3(0f, H * 0.36f, D * 0.5f + 0.004f);
        var model = GameArt.SpawnModel("Decor/LecteurCarte", reader, H);
        if (model != null)
        {
            Bounds b = GameArt.LocalBounds(model.transform);
            model.transform.localPosition += new Vector3(0f, -H * 0.5f, -b.max.z + D * 0.5f);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            Material steel = GameArt.Lit("LecteurAcier", new Color(0.46f, 0.47f, 0.48f), GameArt.Noise("rust", 64, 0.75f, 0.25f, 19), 0.55f);
            steel.SetFloat("_Metallic", 0.7f);
            Prim(reader, new Vector3(0f, 0f, -D * 0.15f), new Vector3(W + 0.03f, H + 0.03f, D * 0.3f), steel);   // plaque murale
            Prim(reader, Vector3.zero, new Vector3(W, H, D), steel);
            Prim(reader, new Vector3(0f, -H * 0.12f, D * 0.5f + 0.001f), new Vector3(W * 0.75f, 0.012f, 0.004f), dark);   // fente
            Prim(reader, new Vector3(0f, H * 0.12f, D * 0.5f + 0.001f), new Vector3(W * 0.6f, H * 0.22f, 0.003f), dark);  // plaque gravée
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    Prim(reader, new Vector3(sx * W * 0.38f, sy * H * 0.42f, D * 0.5f + 0.002f), new Vector3(0.012f, 0.012f, 0.004f), GameArt.Metal, PrimitiveType.Cylinder)
                        .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        var bulb = Prim(reader, ledPos, new Vector3(0.018f, 0.018f, 0.012f), GameArt.Unlit("VoyantRouge", LedRed), PrimitiveType.Sphere);
        bulb.name = "Led";
        led = bulb.GetComponent<Renderer>();
        ledGlow = new GameObject("LueurLed").AddComponent<Light>();
        ledGlow.transform.SetParent(reader, false);
        ledGlow.transform.localPosition = ledPos + Vector3.forward * 0.06f;
        ledGlow.type = LightType.Point;
        ledGlow.range = 0.7f;
        ledGlow.intensity = LedLight;
        ledGlow.shadows = LightShadows.None;
    }

    public void SetOpen(bool open, bool animate)
    {
        if (open && !Open && animate) GameAudio.Play3D("lab_door", transform.position, 1f, 20f, 0.05f);
        Open = open;
        if (!animate) progress = open ? 1f : 0f;
        if (led != null) led.sharedMaterial = open ? GameArt.Unlit("VoyantVert", LedGreen) : GameArt.Unlit("VoyantRouge", LedRed);
        // Même intensité lumineuse, rouge ou verte.
        if (ledGlow != null) { ledGlow.color = open ? LedGreen : LedRed; ledGlow.intensity = LedLight; }
        Apply();
    }

    void Update()
    {
        float target = Open ? 1f : 0f;
        if (Mathf.Approximately(progress, target)) return;
        progress = Mathf.MoveTowards(progress, target, Time.deltaTime / 1.2f);
        Apply();
    }

    void Apply()
    {
        slab.localPosition = Vector3.Lerp(closedPos, openPos, Mathf.SmoothStep(0f, 1f, progress));
        // Ouverte (même à moitié), on passe ; le collider suit le battant.
        var col = GetComponent<BoxCollider>();
        if (col != null)
        {
            col.center = slab.localPosition;
            col.enabled = progress < 0.6f;
        }
    }

    // La led n'a pas de contour : sinon, la porte visée au moment de passer la carte gardait en mémoire la led rouge et la
    // remettait en retirant le contour (led rouge, lueur verte).
    protected override bool HasOutline(Renderer r) => r != led;

    public override bool CanInteract => !Open && GameSession.Instance != null && GameSession.Instance.SelectedItem == Card;
    public override string Prompt => Loc.T(Index == 2 ? "Utiliser la Carte Magnétique 2" : "Utiliser la Carte Magnétique 1");
    public override void Interact() => GameSession.Instance.UseControlCard(Index);

    void OnDestroy()
    {
        if (doors[Index] == this) doors[Index] = null;
    }
}

// Porte du Bureau L.I.V. (V0.7.4) : entrouverte, marquée "L.I.V." (V0.7.26 : à la main, sur un écriteau ocre) côté Vestiaire. Un joueur
// la pousse (objet interactif) : elle s'ouvre en grand, chez tous (état tenu par l'hôte, GameSession.LivDoorPushed).
public class LivDoor : Interactable
{
    public static LivDoor Current { get; private set; }
    const float AjarAngle = 38f, PushedAngle = 102f, SwingTime = 0.9f;
    // Taille des caractères de "L.I.V." (V0.7.32 : le texte du secret en dépend, SecretDogTextScale).
    public static float SignCharSize { get; private set; } = 0.005f;
    bool pushed;
    float angle = AjarAngle;

    // 'hinge' : pied de la charnière (côté nord de l'ouverture) ; fermée, la porte s'étend vers le sud.
    // V0.7.26 (Note 11) : vieille porte de bureau en bois orangé, une fenêtre étroite à cadre noir, un petit écriteau ocre où
    // "L.I.V." est écrit à la main, en blanc (plus de lettres lumineuses en relief).
    // Écriteau ocre (largeur, hauteur) ; le texte en occupe au plus 70 %, incliné de 3°.
    const float SignWidth = 0.24f, SignHeight = 0.06f, SignFill = 0.7f, SignTilt = 3f;

    // Taille de caractère pour que 'text' tienne dans maxW x maxH une fois incliné de 'tilt' degrés (mesure faite à part, droite).
    static float FitCharSize(TextMesh text, float maxW, float maxH, float tilt)
    {
        var probe = new GameObject("MesureTexte");
        var t = probe.AddComponent<TextMesh>();
        t.font = text.font;
        t.fontSize = text.fontSize;
        t.characterSize = text.characterSize;
        t.anchor = text.anchor;
        t.alignment = text.alignment;
        t.richText = text.richText;
        t.text = text.text;
        probe.GetComponent<MeshRenderer>().sharedMaterial = text.GetComponent<MeshRenderer>().sharedMaterial;
        Vector3 size = probe.GetComponent<MeshRenderer>().bounds.size;
        Object.DestroyImmediate(probe);
        if (size.x < 1e-5f || size.y < 1e-5f) return text.characterSize;
        float a = tilt * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Abs(Mathf.Sin(a));
        // Encombrement du rectangle incliné.
        float w = size.x * cos + size.y * sin, h = size.x * sin + size.y * cos;
        return text.characterSize * Mathf.Min(maxW / w, maxH / h);
    }

    public static LivDoor Create(Transform parent, Vector3 hinge, float width, float height)
    {
        var go = new GameObject("PorteLIV");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = hinge;
        var door = go.AddComponent<LivDoor>();
        SignCharSize = BuildLeaf(go.transform, width, height, "L.I.V.");
        Current = door;
        door.SetPushed(GameSession.LivDoorPushed, false);
        return door;
    }

    // V0.8.2 (17.3) : porte du Bureau SYM, identique à celle du Bureau L.I.V. mais fermée, "SYM" sur l'écriteau (côté 'yaw' + 180°,
    // à l'extérieur du Bureau). Simple décor : ni objet interactif, ni état partagé.
    public static GameObject CreateClosed(Transform parent, Vector3 hinge, float yaw, float width, float height, string label)
    {
        var go = new GameObject("Porte" + label);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = hinge;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        BuildLeaf(go.transform, width, height, label);
        return go;
    }

    // Battant, fenêtre, poignées et écriteau ocre ; renvoie la taille de caractère du texte de l'écriteau.
    static float BuildLeaf(Transform door, float width, float height, string signText)
    {
        var go = door.gameObject;
        Material wood = GameArt.Lit("PorteBureauBoisOrange", new Color(0.62f, 0.34f, 0.15f), GameArt.Noise("wood", 128, 0.78f, 0.22f, 13), 0.35f);
        Material metal = GameArt.Lit("PoigneeLaiton", new Color(0.7f, 0.56f, 0.3f), null, 0.8f);
        Material black = GameArt.Lit("CadreFenetrePorte", new Color(0.03f, 0.03f, 0.03f), null, 0.3f);
        Material glass = GameArt.Lit("VitrePorteLIV", new Color(0.05f, 0.06f, 0.07f), null, 0.95f);
        Material ochre = GameArt.Lit("EcriteauOcre", new Color(0.72f, 0.55f, 0.22f), null, 0.55f);
        const float thick = 0.05f;
        var leaf = GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, height * 0.5f, -width * 0.5f), new Vector3(thick, height, width), wood);
        leaf.AddComponent<BoxCollider>();
        // Fenêtre étroite, côté poignée : cadre noir et vitre sombre, sur les deux faces.
        float wz = -width * 0.6f, wy = height * 0.66f, ww = 0.13f, wh = 0.62f;
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (thick * 0.5f + 0.004f);
            Part(go.transform, new Vector3(x, wy, wz), new Vector3(0.008f, wh + 0.06f, ww + 0.06f), black);
            Part(go.transform, new Vector3(x + s * 0.003f, wy, wz), new Vector3(0.004f, wh, ww), glass);
            // Poignée ronde.
            var knob = GameArt.Prim(PrimitiveType.Sphere, go.transform, new Vector3(s * 0.05f, 1.0f, -width + 0.09f), Vector3.one * 0.06f, metal);
            foreach (var c in knob.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        }
        // Écriteau ocre au-dessus de la fenêtre (côté Vestiaire, -X), "L.I.V." écrit à la main en blanc.
        float py = wy + wh * 0.5f + 0.13f;
        Part(go.transform, new Vector3(-(thick * 0.5f + 0.006f), py, wz), new Vector3(0.01f, SignHeight, SignWidth), ochre);
        var label = new GameObject("LIV").transform;
        label.SetParent(go.transform, false);
        label.localPosition = new Vector3(-(thick * 0.5f + 0.0125f), py, wz);
        label.localRotation = Quaternion.Euler(0f, 90f, 0f);
        var text = GameArt.CreateText(label, "Manuscrit", Vector3.zero, 0.02f, new Color(0.97f, 0.96f, 0.93f));
        if (ProtocolBoard.Hand != null)
        {
            text.font = ProtocolBoard.Hand;
            text.GetComponent<MeshRenderer>().sharedMaterial = ProtocolBoard.HandMaterial;
        }
        text.fontSize = 64;
        text.text = signText;
        // Plus petit, et toujours dans l'écriteau : la taille est mesurée sur le texte lui-même (police manuscrite, ou celle de
        // secours), puis ramenée à l'intérieur de l'écriteau, marge et légère inclinaison comprises.
        text.characterSize = FitCharSize(text, SignWidth * SignFill, SignHeight * SignFill, SignTilt);
        text.transform.localRotation = Quaternion.Euler(0f, 0f, SignTilt);
        return text.characterSize;
    }

    static void Part(Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameArt.Prim(PrimitiveType.Cube, parent, pos, size, mat);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public void SetPushed(bool value, bool animate)
    {
        if (value && !pushed && animate) GameAudio.Play3D("door_open", transform.position + Vector3.up, 1f, 15f, 0.05f);   // V0.7.26 (14) : Ouvrir_Porte
        // V0.7.32 (Note 02) : 2 s après, le portrait de Pavlov tombe.
        if (value != pushed || !value) FallingPortrait.Current?.Set(value, animate);
        pushed = value;
        if (!animate) angle = pushed ? PushedAngle : AjarAngle;
        Apply();
    }

    void Update()
    {
        float target = pushed ? PushedAngle : AjarAngle;
        if (Mathf.Approximately(angle, target)) return;
        angle = Mathf.MoveTowards(angle, target, (PushedAngle - AjarAngle) / SwingTime * Time.deltaTime);
        Apply();
    }

    // Elle pivote vers le Bureau (+X).
    void Apply() => transform.localRotation = Quaternion.Euler(0f, -angle, 0f);

    public override bool CanInteract => !pushed;
    public override string Prompt => Loc.T("Pousser la porte");
    public override void Interact() => GameSession.Instance.PushLivDoor();

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}

// Lumière qui grésille : allumée presque tout le temps, avec des coupures brèves et irrégulières (plafonnier de l'Ascenseur).
public class FlickeringLight : MonoBehaviour
{
    Light lamp;
    float baseIntensity, nextChange;

    void Awake()
    {
        lamp = GetComponent<Light>();
        baseIntensity = lamp.intensity;
    }

    void Update()
    {
        if (Time.time < nextChange) return;
        bool off = lamp.intensity > 0.01f && Random.value < 0.35f;
        lamp.intensity = off ? 0f : baseIntensity * Random.Range(0.6f, 1f);
        nextChange = Time.time + (off ? Random.Range(0.03f, 0.18f) : Random.Range(0.08f, 1.6f));
    }
}
