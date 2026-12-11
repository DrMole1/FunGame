using System.Collections.Generic;
using UnityEngine;

// V0.7.26 (chapitre 17.3, Notes 09 à 11) :
// - Ascenseur : murs de tôle sale barrés de bandes de rouille, grille en accordéon qui ferme 20 % de l'entrée, plafond grillagé et
//   plancher de lattes, plafonnier qui clignote frénétiquement, boîtiers électriques (Meshy) à la place du panneau de commande, diode
//   grillagée éteinte (Meshy) à la place de l'indicateur d'étage au-dessus de l'entrée.
// - Bureau L.I.V. : murs de béton gris, plancher de lattes, plinthes du Vestiaire, plafond de béton plus clair, plus de néon : une
//   ampoule qui se balance (celle des Blockhaus), lumière vacillante ; vieux bureau, papiers grisés au sol (Meshy), lampadaire des
//   Blockhaus, portrait de Pavlov dans un cadre du Château, penché de 20° vers la droite (V0.7.27 : derrière le bureau, face à la porte).
//   V0.7.34 (Note 01) : commode des Blockhaus et sa Peluche Singe à la place du lampadaire, images Bureau_LIV_03 à 05, porte-photo
//   (photo de L.I.V.) et trois cloches décoratives sur le bureau ; Affiche au fond du Vestiaire.
// - Vestiaire : néons éteints, qui clignotent par moments (DeadNeon). Au Bouton Rouge, les costumes vides des skins choisis par les
//   joueurs disparaissent, et une piste de sang va de l'Ascenseur jusque sous l'un d'eux (même tirage chez tous : graine de la partie).
public static partial class ControlWing
{
    // ---------- Ascenseur ----------

    // V0.8.2 : 'liftX' (le même ascenseur sert aussi au Bureau SYM) ; renvoie le boîtier de la cabine (objet interactif).
    static LiftBox BuildLift(Transform parent, System.Action<Vector3, Vector3> box, float zn, float liftX, int liftId)
    {
        var lift = new GameObject("Ascenseur").transform;
        lift.SetParent(parent, false);
        float x = liftX, w = LiftWidth * 0.5f, z0 = zn, z1 = zn + LiftDepth, h = LiftHeight;
        Material walls = GameArt.Lit("AscenseurTole", Color.white, LiftWallTexture(), 0.25f);
        Material grill = GameArt.Lit("AscenseurGrille", Color.white, GrillTexture(), 0.4f);
        Material dark = GameArt.Lit("AscenseurCadreNoir", new Color(0.05f, 0.05f, 0.05f), null, 0.45f);

        var wallMesh = new Mesh2();
        float tex = 1f / h;
        wallMesh.Quad(new Vector3(x - w, 0f, z1), new Vector3(x + w, 0f, z1), new Vector3(x + w, h, z1), new Vector3(x - w, h, z1), tex);
        wallMesh.Quad(new Vector3(x - w, 0f, z0), new Vector3(x - w, 0f, z1), new Vector3(x - w, h, z1), new Vector3(x - w, h, z0), tex);
        wallMesh.Quad(new Vector3(x + w, 0f, z1), new Vector3(x + w, 0f, z0), new Vector3(x + w, h, z0), new Vector3(x + w, h, z1), tex);
        GameArt.MeshObject("Parois", lift, wallMesh.Build("ParoisAscenseur"), walls);
        // V0.7.27 (Note 15) : vieux plancher de lattes usées, en relief.
        WornFloor(lift, "Plancher", new Vector3(x - w, 0f, z0), Vector3.right, Vector3.forward, LiftWidth, LiftDepth, 1931);
        var ceilMesh = new Mesh2();
        ceilMesh.Quad(new Vector3(x - w, h, z1), new Vector3(x + w, h, z1), new Vector3(x + w, h, z0), new Vector3(x - w, h, z0), 1f);
        GameArt.MeshObject("Plafond", lift, ceilMesh.Build("PlafondAscenseur"), grill);
        // Cornière noire autour du plafond grillagé. Côté entrée, elle s'arrête 5 mm derrière le mur du Vestiaire : avant, sa face (et le
        // bout des cornières latérales) était dans le plan du mur, au-dessus de la porte, et scintillait vue du Vestiaire.
        const float back = 0.005f;
        foreach (float s in new[] { -1f, 1f })
        {
            Deco(lift, new Vector3(x + s * (w - 0.04f), h - 0.04f, (z0 + back + z1) * 0.5f), new Vector3(0.08f, 0.08f, LiftDepth - back), dark);
            Deco(lift, new Vector3(x, h - 0.04f, s < 0f ? z0 + back + 0.04f : z1 - 0.04f), new Vector3(LiftWidth, 0.08f, 0.08f), dark);
        }
        // V0.7.27 (Note 12) : plinthes identiques aux bandes noires du plafond, au pied des trois parois et du mur de l'entrée (de part
        // et d'autre de l'ouverture), et les mêmes bandes debout dans les quatre coins.
        float opening = LiftOpening * 0.5f;
        Deco(lift, new Vector3(x, 0.04f, z1 - 0.04f), new Vector3(LiftWidth, 0.08f, 0.08f), dark);
        foreach (float s in new[] { -1f, 1f })
        {
            Deco(lift, new Vector3(x + s * (w - 0.04f), 0.04f, (z0 + back + z1) * 0.5f), new Vector3(0.08f, 0.08f, LiftDepth - back), dark);
            Deco(lift, new Vector3(x + s * (w + opening) * 0.5f, 0.04f, z0 + back + 0.04f), new Vector3(w - opening, 0.08f, 0.08f), dark);
            Deco(lift, new Vector3(x + s * (w - 0.04f), h * 0.5f, z1 - 0.04f), new Vector3(0.08f, h - 0.16f, 0.08f), dark);
            Deco(lift, new Vector3(x + s * (w - 0.04f), h * 0.5f, z0 + back + 0.04f), new Vector3(0.08f, h - 0.16f, 0.08f), dark);
        }
        // Collisions de la cabine.
        box(new Vector3(x, -0.5f, (z0 + z1) * 0.5f), new Vector3(LiftWidth + 0.6f, 1f, LiftDepth));
        box(new Vector3(x, h + 0.5f, (z0 + z1) * 0.5f), new Vector3(LiftWidth + 0.6f, 1f, LiftDepth));
        box(new Vector3(x, h * 0.5f, z1 + 0.15f), new Vector3(LiftWidth + 0.6f, h, 0.3f));
        foreach (float s in new[] { -1f, 1f }) box(new Vector3(x + s * (w + 0.15f), h * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.3f, h, LiftDepth));

        // Encadrement noir côté couloir. Son dos s'arrête 5 mm avant le mur : avant, il était dans le plan même de la face du mur
        // tournée vers la cabine, et vu de l'intérieur de l'Ascenseur, les deux se mélangeaient en dents de scie autour de l'entrée.
        float o = LiftOpening * 0.5f, frameZ = z0 - FrameDepth * 0.5f - 0.005f;
        foreach (float s in new[] { -1f, 1f })
            Deco(lift, new Vector3(x + s * (o + 0.04f), LiftDoorHeight * 0.5f, frameZ), new Vector3(0.08f, LiftDoorHeight, FrameDepth), dark);
        Deco(lift, new Vector3(x, LiftDoorHeight + 0.04f, frameZ), new Vector3(LiftOpening + 0.16f, 0.08f, FrameDepth), dark);

        // Grille en accordéon repliée sur la gauche (vue du couloir) : elle ferme 20 % de l'entrée.
        float gateW = LiftOpening * GateClosed;
        ScissorGate(lift, new Vector3(x - o, 0f, z0 + 0.06f), gateW, LiftDoorHeight - 0.02f);
        // V0.7.27 (Note 08) : une deuxième grille collée à la première (montants côte à côte), elles ferment 40 % de l'entrée.
        ScissorGate(lift, new Vector3(x - o + gateW + 0.024f, 0f, z0 + 0.06f), gateW, LiftDoorHeight - 0.02f);
        box(new Vector3(x - o + gateW + 0.012f, LiftDoorHeight * 0.5f, z0 + 0.06f), new Vector3(gateW * 2f + 0.024f, LiftDoorHeight, 0.08f));

        // Boîtier électrique dans la cabine (à la place du panneau de commande arraché).
        // V0.8.2 (17.3) : objet interactif (ascenseur désactivé : un son ; activé : téléportation).
        var cabinBox = WallModel("BoitierAscenseur", lift, new Vector3(x + w, 1.25f, z0 + 0.7f), Vector3.left, 0.55f, Quaternion.identity);
        var liftBox = LiftBox.Create(cabinBox, lift, new Vector3(x + w, 1.25f, z0 + 0.7f), Vector3.left, liftId, new Vector3(x - 0.15f, 0.95f, (z0 + z1) * 0.5f));
        // V0.8.2 : sur le palier, à droite de l'entrée, plus de boîtier : une aération (celle de la Control Room) au Vestiaire, rien au
        // Bureau SYM.
        if (liftId != LiftBox.Sym)
            WallModel("Decor/Ventilation", lift, new Vector3(x + o + VentFromOpening, VentHeight, z0), Vector3.back, VentSize, Quaternion.identity);
        // Diode grillagée, éteinte, au-dessus de l'entrée (son socle contre le mur).
        WallModel("DiodeAscenseur", lift, new Vector3(x, LiftDoorHeight + 0.32f, z0), Vector3.back, 0.34f, Quaternion.Euler(-90f, 0f, 0f));

        // Plafonnier grillagé qui clignote frénétiquement.
        Material lampOn = GameArt.Emissive("PlafonnierAscenseurAllume", new Color(0.95f, 0.92f, 0.8f), new Color(1.4f, 1.3f, 1.05f));
        Material lampOff = GameArt.Lit("PlafonnierAscenseurEteint", new Color(0.35f, 0.34f, 0.32f), null, 0.6f);
        var globe = Deco(lift, new Vector3(x, h - 0.09f, (z0 + z1) * 0.5f), new Vector3(0.26f, 0.1f, 0.26f), lampOn, PrimitiveType.Sphere);
        for (int k = 0; k < 3; k++)
        {
            var ring = Deco(lift, new Vector3(x, h - 0.06f - k * 0.025f, (z0 + z1) * 0.5f), new Vector3(0.29f - k * 0.04f, 0.006f, 0.29f - k * 0.04f), dark, PrimitiveType.Cylinder);
            ring.name = "Cage";
        }
        var bulb = new GameObject("Plafonnier").AddComponent<Light>();
        bulb.transform.SetParent(lift, false);
        bulb.transform.localPosition = new Vector3(x, h - 0.3f, (z0 + z1) * 0.5f);
        bulb.type = LightType.Point;
        bulb.color = new Color(1f, 0.92f, 0.78f);
        bulb.range = 4f;
        bulb.intensity = 1.2f;
        bulb.shadows = LightShadows.None;
        bulb.gameObject.AddComponent<FranticBlink>().Init(globe.GetComponent<Renderer>(), lampOn, lampOff);
        return liftBox;
    }

    const float GateClosed = 0.2f, FrameDepth = 0.04f;
    // Aération du palier du Vestiaire : distance du bord de l'entrée à son centre, hauteur de son centre, plus grande dimension.
    const float VentFromOpening = 0.6f, VentHeight = 1.4f, VentSize = 0.6f;
    // Casier du Bureau : centre à 1,65 m du mur de la porte (sa porte poussée n'y arrive pas) ; porte du milieu entrouverte de 25°.
    const float OfficeLockerX = 1.65f;
    static readonly float[] OfficeLockerAjar = { 0f, 25f, 0f };

    // Grille extensible repliée : montants verticaux et croisillons en X, en métal sombre.
    static void ScissorGate(Transform parent, Vector3 foot, float width, float height)
    {
        var gate = new GameObject("GrilleAccordeon").transform;
        gate.SetParent(parent, false);
        gate.localPosition = foot;
        Material metal = GameArt.Lit("GrilleAscenseur", new Color(0.22f, 0.18f, 0.12f), null, 0.7f);
        const int bars = 5, rows = 9;
        float step = width / (bars - 1), rowH = (height - 0.12f) / rows;
        for (int b = 0; b < bars; b++) Deco(gate, new Vector3(b * step, height * 0.5f, 0f), new Vector3(0.022f, height, 0.03f), metal);
        foreach (float y in new[] { 0.04f, height - 0.04f }) Deco(gate, new Vector3(width * 0.5f, y, 0f), new Vector3(width + 0.03f, 0.03f, 0.035f), metal);
        float diag = Mathf.Sqrt(step * step + rowH * rowH), angle = Mathf.Atan2(rowH, step) * Mathf.Rad2Deg;
        for (int b = 0; b < bars - 1; b++)
            for (int r = 0; r < rows; r++)
            {
                Vector3 c = new Vector3((b + 0.5f) * step, 0.06f + (r + 0.5f) * rowH, 0f);
                foreach (float s in new[] { -1f, 1f })
                {
                    var bar = Deco(gate, c + Vector3.forward * (s * 0.008f), new Vector3(diag, 0.012f, 0.008f), metal);
                    bar.transform.localRotation = Quaternion.Euler(0f, 0f, s * angle);
                }
            }
    }

    // Modèle Meshy plaqué contre un mur : 'size' = sa plus grande dimension ; 'turn' : rotation propre du modèle (avant de le tourner
    // face à 'inward') ; il est reculé jusqu'à toucher le mur.
    static GameObject WallModel(string model, Transform parent, Vector3 wallPoint, Vector3 inward, float size, Quaternion turn)
    {
        var holder = new GameObject(model).transform;
        holder.SetParent(parent, false);
        holder.localPosition = wallPoint;
        holder.localRotation = Quaternion.LookRotation(inward);
        var go = GameArt.SpawnModel(model, holder, 1f);
        if (go == null) { Object.Destroy(holder.gameObject); return null; }
        go.transform.localRotation = turn * go.transform.localRotation;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Bounds b = BoundsIn(holder, go);
        float k = size / Mathf.Max(0.01f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
        go.transform.localScale *= k;
        b = BoundsIn(holder, go);
        // Le dos (le plus petit z du repère du support, face au mur) contre le mur ; centré sur le point.
        go.transform.localPosition -= new Vector3(b.center.x, b.center.y, b.min.z - 0.005f);
        return holder.gameObject;
    }

    // Boîte englobante des rendus de 'go' dans le repère de 'frame'.
    static Bounds BoundsIn(Transform frame, GameObject go)
    {
        bool any = false;
        var result = new Bounds();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = frame.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    // ---------- Bureau L.I.V. ----------

    static void BuildOffice(Transform parent, System.Action<Vector3, Vector3> box)
    {
        var office = new GameObject("BureauLIV").transform;
        office.SetParent(parent, false);
        NoticeSpot = null;
        float x0 = VestEast + 0.3f, x1 = WingEast, z = VestiaireZ, hw = OfficeWidth * 0.5f, h = VestHeight;
        float zs = z - hw, zn = z + hw, cx = (x0 + x1) * 0.5f;
        Material wallMat = GameArt.Lit("BureauBetonGris", new Color(0.44f, 0.44f, 0.43f), GameArt.Noise("concrete", 128, 0.8f, 0.25f, 31), 0.1f);
        Material ceilMat = GameArt.Lit("BureauPlafondClair", new Color(0.62f, 0.62f, 0.6f), GameArt.Noise("concrete", 128, 0.85f, 0.2f, 37), 0.05f);
        var ceil = new Mesh2();
        ceil.Quad(new Vector3(x0, h, zn), new Vector3(x1, h, zn), new Vector3(x1, h, zs), new Vector3(x0, h, zs), 0.5f);
        var walls = new Mesh2();
        walls.PlateWithHole(new Vector3(x0, 0f, z), Vector3.forward, Vector3.up, -hw, hw, 0f, h,
            (x, y) => Mathf.Abs(x) < OfficeDoorWidth * 0.5f && y < OfficeDoorHeight, 0.05f, 0f, 1f, 2.5f);
        walls.Quad(new Vector3(x1, 0f, zs), new Vector3(x1, h, zs), new Vector3(x1, h, zn), new Vector3(x1, 0f, zn), 0.5f);
        walls.Quad(new Vector3(x0, 0f, zs), new Vector3(x1, 0f, zs), new Vector3(x1, h, zs), new Vector3(x0, h, zs), 0.5f);
        walls.Quad(new Vector3(x0, 0f, zn), new Vector3(x0, h, zn), new Vector3(x1, h, zn), new Vector3(x1, 0f, zn), 0.5f);
        // V0.7.27 (Note 15) : vieux plancher de lattes usées, en relief (les lattes dans la longueur du Bureau).
        WornFloor(office, "SolBureau", new Vector3(x0, 0f, zs), Vector3.forward, Vector3.right, OfficeWidth, x1 - x0, 1947);
        GameArt.MeshObject("PlafondBureau", office, ceil.Build("PlafondBureau"), ceilMat);
        GameArt.MeshObject("MursBureau", office, walls.Build("MursBureau"), wallMat);
        box(new Vector3(cx, -0.5f, z), new Vector3(OfficeLength + 0.6f, 1f, OfficeWidth + 0.6f));
        box(new Vector3(cx, h + 0.5f, z), new Vector3(OfficeLength + 0.6f, 1f, OfficeWidth + 0.6f));
        box(new Vector3(x1 + 0.15f, h * 0.5f, z), new Vector3(0.3f, h, OfficeWidth));
        box(new Vector3(cx, h * 0.5f, zs - 0.15f), new Vector3(OfficeLength, h, 0.3f));
        box(new Vector3(cx, h * 0.5f, zn + 0.15f), new Vector3(OfficeLength, h, 0.3f));

        // Plinthes (celles du Vestiaire), pas sous la porte.
        Material plinth = GameArt.Lit("PlintheVestiaire", new Color(0.42f, 0.42f, 0.41f), GameArt.Noise("concrete", 128, 0.8f, 0.2f, 17), 0.08f);
        const float ph = 0.3f, pr = 0.12f;
        Deco(office, new Vector3(cx, ph * 0.5f, zs + pr * 0.5f), new Vector3(OfficeLength, ph, pr), plinth);
        Deco(office, new Vector3(cx, ph * 0.5f, zn - pr * 0.5f), new Vector3(OfficeLength, ph, pr), plinth);
        Deco(office, new Vector3(x1 - pr * 0.5f, ph * 0.5f, z), new Vector3(pr, ph, OfficeWidth - 2f * pr), plinth);
        float da = z - OfficeDoorWidth * 0.5f, db = z + OfficeDoorWidth * 0.5f;
        Deco(office, new Vector3(x0 + pr * 0.5f, ph * 0.5f, (zs + pr + da) * 0.5f), new Vector3(pr, ph, da - zs - pr), plinth);
        Deco(office, new Vector3(x0 + pr * 0.5f, ph * 0.5f, (db + zn - pr) * 0.5f), new Vector3(pr, ph, zn - pr - db), plinth);

        // Encadrement noir dans l'épaisseur du mur, et la porte entrouverte (charnière côté nord, elle s'ouvre vers le Bureau).
        var frame = new GameObject("PorteBureau").transform;
        frame.SetParent(office, false);
        frame.localPosition = new Vector3(VestEast + 0.15f, 0f, z);
        frame.localRotation = Quaternion.Euler(0f, -90f, 0f);
        DoorFrame.Inset(frame, Vector3.zero, OfficeDoorWidth * 0.5f, OfficeDoorHeight, 0.06f, 0.32f);
        LivDoor.Create(office, new Vector3(x0 + 0.03f, 0f, z + OfficeDoorWidth * 0.5f - 0.04f), OfficeDoorWidth - 0.1f, OfficeDoorHeight - 0.04f);

        var rnd = new System.Random(1989);
        // Plus de néon : une ampoule nue qui se balance au plafond, à la lumière vacillante.
        var bulb = WorldBuilder.AddBulb(office, office.TransformPoint(new Vector3(cx, h, z)), rnd, true);
        if (bulb != null)
        {
            bulb.IgnoreCurfew = true;
            // V0.7.34 : éteinte (lumière et filament) une fois la Peluche Singe de la commode ramassée.
            bulb.Gate = () => !GameSession.LivOfficeDark;
        }
        OfficeBulb = bulb != null ? bulb.transform : null;

        // Vieux bureau (Meshy), tiroirs vers le mur du fond, et sa chaise, reculée et de travers.
        float dx = x1 - 1.9f;
        var desk = GameArt.SpawnModelFloor("BureauLIV", office, 1.6f);
        Bounds deskBounds = new Bounds();
        if (desk != null)
        {
            desk.transform.localPosition = new Vector3(dx, 0f, z - 0.3f);
            desk.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            foreach (var c in desk.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Bounds b = BoundsIn(office, desk);
            box(b.center, b.size);
            deskBounds = b;
        }
        var chair = BuildChair(office, new Vector3(dx + 1f, 0f, z - 0.1f), -110f);
        // Casier à trois portes (celui du Vestiaire, en décor : portes fixes, celle du milieu entrouverte) contre le mur nord, son dos
        // juste devant la plinthe (avant : un classeur fait de deux cubes).
        Lockers.Build(office, new Vector3(x0 + OfficeLockerX, 0f, zn - 0.12f - 0.01f - Lockers.Depth), Vector3.back, box, -1, OfficeLockerAjar);

        // V0.7.34 (Note 01) : plus de lampadaire ; à sa place, dans l'angle nord-est, la commode des Blockhaus, dos au mur du fond,
        // tournée vers la porte. Une Peluche Singe est posée dessus (par l'hôte, au début de la partie : CommodeTop).
        Bounds commode = BuildCommode(office, x1, zn, box);

        // V0.7.31 (17.3) : chien empaillé sur sa plinthe noire, dans l'angle derrière le bureau (en face du lampadaire).
        BuildStuffedDog(office, new Vector3(x1 - 0.86f, 0f, zs + 0.86f), box);

        // V0.7.27 (Note 13) : feuilles A4 grisées, cinq fois plus nombreuses, au sol et sur le bureau ; elles s'envolent quand on
        // passe dessus (avant : 4 tas de papiers Meshy). Pas sous le bureau, la chaise, le casier ni le lampadaire.
        var avoid = new List<Rect>
        {
            new Rect(chair.localPosition.x - 0.35f, chair.localPosition.z - 0.35f, 0.7f, 0.7f),
            new Rect(x0 + OfficeLockerX - 1f, zn - 0.8f, 2f, 0.8f),
            new Rect(commode.min.x - 0.1f, commode.min.z - 0.1f, commode.size.x + 0.1f, commode.size.z + 0.1f),
            new Rect(x1 - 1.4f, zs, 1.4f, 1.4f),
        };
        if (desk != null) avoid.Add(new Rect(deskBounds.min.x - 0.05f, deskBounds.min.z - 0.05f, deskBounds.size.x + 0.1f, deskBounds.size.z + 0.1f));
        ScatterSheets(office, new Rect(x0, zs, x1 - x0, zn - zs), deskBounds, avoid, rnd);


        // V0.7.32 (Note 02) : affiche Bureau_LIV_01 (à même le mur) et diplôme Bureau_LIV_02 (encadré), au mur sud.
        Poster(office, TableauxArt.Bureau01, new Vector3(cx - 1.2f, 1.75f, zs), Vector3.forward, 1.3f);
        Portrait(office, new Vector3(cx + 0.6f, 1.75f, zs), Vector3.forward, TableauxArt.Bureau02, "TableauDiplome", 0f, 1f, 0.8f);

        // V0.7.34 (Note 01) : Bureau_LIV_04 derrière la commode, à côté du portrait de Pavlov (mur du fond), Bureau_LIV_05 au-dessus des
        // casiers, Bureau_LIV_03 à côté de la porte, à hauteur des yeux (côté sud : la porte poussée s'ouvre côté nord).
        // Bureau_LIV_04 : quatre fois la plus grande taille qui tenait entre la commode et le portrait (environ 3,1 x 2,3 m), derrière
        // la Peluche Singe, à 0,2 m de l'angle nord (le portrait de Pavlov est décalé vers le sud pour lui laisser la place). Son bas est
        // un peu plus haut que le plateau de la commode, son haut sous le plafond.
        float portraitEdge = z + PortraitClearance, gap = commode.size.z > 0f ? commode.min.z - portraitEdge : 0.9f;
        float liv04H = 4f * PosterHeightForWidth(TableauxArt.Bureau04, gap - 0.04f, 0.75f);
        liv04H = Mathf.Min(liv04H, h - 0.4f);
        float liv04W = TableauxArt.Bureau04 != null ? liv04H * ImageAspects.Of(TableauxArt.Bureau04) : liv04H;
        float liv04Z = Mathf.Max(zs + 0.05f + liv04W * 0.5f, zn - Liv04FromCorner - liv04W * 0.5f);
        float liv04Y = Mathf.Min((commode.size.y > 0f ? commode.max.y : 0.9f) + Liv04AboveCommode + liv04H * 0.5f, h - 0.1f - liv04H * 0.5f);
        Poster(office, TableauxArt.Bureau04, new Vector3(x1, liv04Y, liv04Z), Vector3.left, liv04H);

        // Portrait de Pavlov dans un cadre du Château, penché de 20° vers la droite, sur le mur du fond. V0.7.34 : décalé vers le sud
        // pour laisser PortraitGap entre lui (cadre penché compris) et Bureau_LIV_04, et un peu plus haut (avant : face à la porte).
        var portrait = Portrait(office, new Vector3(x1, PortraitWallHeight, z), Vector3.left);
        if (portrait != null && portrait.childCount > 0)
        {
            Bounds pb = BoundsIn(office, portrait.gameObject);
            // Bord de l'affiche, penchée de 1,5° (Poster) : ses coins débordent un peu.
            float tilt = 1.5f * Mathf.Deg2Rad, posterEdge = liv04Z - (liv04W * 0.5f * Mathf.Cos(tilt) + liv04H * 0.5f * Mathf.Sin(tilt));
            float shift = Mathf.Min(0f, posterEdge - PortraitGap - 0.01f - pb.max.z);
            shift = Mathf.Max(shift, zs + 0.15f - pb.min.z);
            portrait.localPosition += Vector3.forward * shift;
        }
        FallingPortrait.Attach(portrait, GameSession.LivDoorPushed);
        float lockerTop = Lockers.Height + 0.15f;
        Poster(office, TableauxArt.Bureau05, new Vector3(x0 + OfficeLockerX, lockerTop + 0.47f, zn), Vector3.back, 0.94f);
        Poster(office, TableauxArt.Bureau03, new Vector3(x0, EyeHeight, z - OfficeDoorWidth * 0.5f - 0.55f), Vector3.right, 0.8f);

        // V0.7.34 (Note 01) : sur le bureau, côté casiers, le porte-photo noir (Meshy) et la photo de L.I.V., tournée vers la chaise ;
        // côté chien, trois cloches décoratives alignées, de la plus grande à la plus petite (simple décor : on ne les ramasse pas).
        if (desk != null)
        {
            float top = deskBounds.max.y;
            Vector3 frameAt = new Vector3(deskBounds.center.x - 0.15f, top, deskBounds.max.z - 0.28f);
            Vector3 toChair = chair.localPosition - frameAt;
            toChair.y = 0f;
            PhotoFrame(office, frameAt, toChair);
            // V0.8.2 (Note 07) : la Notice LIV, posée par l'hôte au début de la partie au milieu du bureau, lisible depuis la chaise, tournée
            // de 20° vers la droite.
            NoticeSpot = new GameObject("NoticeLIV").transform;
            NoticeSpot.SetParent(office, false);
            NoticeSpot.localPosition = new Vector3(deskBounds.center.x + NoticeFromCenter.x, top, deskBounds.center.z + NoticeFromCenter.y);
            Vector3 toReader = chair.localPosition - NoticeSpot.localPosition;
            toReader.y = 0f;
            NoticeSpot.localRotation = Quaternion.LookRotation(toReader) * Quaternion.Euler(0f, NoticeTurn, 0f);
            float bz = deskBounds.min.z + 0.1f;
            for (int k = 0; k < DeskBells.Length; k++)
            {
                float hgt = GameRules.BellHeight * DeskBells[k];
                var bell = GameArt.SpawnModel("ClocheDecorative", office, hgt);
                if (bell == null) break;
                foreach (var c in bell.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                bell.transform.localRotation = Quaternion.Euler(0f, 30f * k, 0f) * bell.transform.localRotation;
                Bounds bb = BoundsIn(office, bell);
                bell.transform.localPosition += new Vector3(deskBounds.center.x - 0.3f - bb.center.x, top - bb.min.y, bz - bb.min.z);
                bz += bb.size.z + 0.06f;
                bell.name = "ClocheDeBureau" + (k + 1);
            }
        }
        VestiairePoster(parent);
    }

    // V0.7.34 : tailles des cloches du bureau (en fraction d'une vraie Cloche Décorative) : 1/5, puis de plus
    // en plus petites, à faible écart.
    const float Liv04FromCorner = 0.2f, Liv04AboveCommode = 0.18f;
    // V0.7.34 : 0,8 m entre le portrait de Pavlov et Bureau_LIV_04 ; centre du portrait à 1,95 m (avant : 1,75 m).
    const float PortraitGap = 0.8f, PortraitWallHeight = 1.95f;
    static readonly float[] DeskBells = { 0.2f, 0.17f, 0.14f };
    // Le portrait de Pavlov (penché de 20°) déborde d'environ 0,63 m de part et d'autre de son centre.
    const float PortraitClearance = 0.66f, EyeHeight = 1.6f;
    // Commode des Blockhaus : sa plus grande dimension (celle d'avant le volume doublé des appartements, pour laisser la place à
    // Bureau_LIV_04 entre elle et le portrait).
    const float OfficeCommodeSize = 1.4f;
    public static Transform CommodeTop { get; private set; }
    // V0.8.2 (Note 07) : emplacement de la Notice LIV sur le bureau (son avant vers le lecteur).
    public static Transform NoticeSpot { get; private set; }
    static readonly Vector2 NoticeFromCenter = new Vector2(0.08f, 0.05f);
    const float NoticeTurn = 20f;
    // Ampoule du Bureau (son du verre brisé).
    public static Transform OfficeBulb { get; private set; }

    // Chaise du Bureau L.I.V. (assise et dossier en bois, pieds en métal) ; V0.8.5 : la même au Bureau SYM.
    static Transform BuildChair(Transform office, Vector3 position, float yaw)
    {
        Material wood = GameArt.Lit("BureauBois", new Color(0.32f, 0.2f, 0.11f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.3f);
        Material metal = GameArt.Lit("BureauMetal", new Color(0.36f, 0.39f, 0.38f), null, 0.5f);
        var chair = new GameObject("Chaise").transform;
        chair.SetParent(office, false);
        chair.localPosition = position;
        chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Deco(chair, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.05f, 0.45f), wood);
        Deco(chair, new Vector3(0f, 0.75f, -0.2f), new Vector3(0.45f, 0.55f, 0.04f), wood);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Deco(chair, new Vector3(sx * 0.19f, 0.22f, sz * 0.19f), new Vector3(0.04f, 0.45f, 0.04f), metal);
        return chair;
    }

    static Bounds BuildCommode(Transform office, float x1, float zn, System.Action<Vector3, Vector3> box)
    {
        CommodeTop = null;
        var commode = GameArt.SpawnModelFloor("Commode", office, OfficeCommodeSize);
        if (commode == null) return new Bounds();
        foreach (var c in commode.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        // Façade (+z du modèle) vers la porte (ouest), dos contre la plinthe du mur du fond, flanc contre celle du mur nord.
        commode.transform.localRotation = Quaternion.LookRotation(Vector3.left);
        Bounds b = BoundsIn(office, commode);
        const float plinth = 0.12f + 0.01f;
        commode.transform.localPosition += new Vector3(x1 - plinth - b.max.x, -b.min.y, zn - plinth - b.max.z);
        b = BoundsIn(office, commode);
        box(b.center, b.size);
        CommodeTop = new GameObject("DessusCommode").transform;
        CommodeTop.SetParent(office, false);
        CommodeTop.localPosition = new Vector3(b.center.x, b.max.y, b.center.z);
        CommodeTop.localRotation = Quaternion.LookRotation(Vector3.left);
        return b;
    }

    // Largeur imposée : la hauteur qui la donne (au plus 'max').
    static float PosterHeightForWidth(Texture2D image, float width, float max) =>
        image == null ? max : Mathf.Min(max, Mathf.Max(0.2f, width) / ImageAspects.Of(image));

    // Porte-photo noir (Meshy, sinon en primitives) sur son chevalet, la photo de L.I.V. dans le cadre, face à 'facing'.
    // V0.8.6 (19, Note 02) : 'image' : une autre photo (celle d'Anastasia, au Bureau SYM).
    const float PhotoFrameHeight = 0.26f;
    static Transform PhotoFrame(Transform parent, Vector3 foot, Vector3 facing, Texture2D image = null)
    {
        var pivot = new GameObject("PortePhoto").transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = foot;
        pivot.localRotation = Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.right);
        Texture2D photo = image != null ? image : TableauxArt.PhotoLiv;
        var model = GameArt.SpawnModel("PortePhoto", pivot, PhotoFrameHeight);
        Vector3 center;
        float w, h, lean;
        if (model != null)
        {
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            model.transform.localRotation = Quaternion.Euler(0f, PhotoFrameModelYaw, 0f) * model.transform.localRotation;
            Bounds b = BoundsIn(pivot, model);
            model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            // Ouverture du cadre (mesurée sur le modèle) : la photo s'y loge, inclinée comme lui.
            center = new Vector3(0f, PhotoFrameHeight * PhotoOpeningCenterY, PhotoFrameHeight * PhotoOpeningFront);
            w = b.size.x * PhotoOpeningWidth;
            h = PhotoFrameHeight * PhotoOpeningHeight;
            lean = PhotoFrameLean;
        }
        else
        {
            Material black = GameArt.Lit("PortePhotoNoir", new Color(0.04f, 0.04f, 0.04f), null, 0.45f);
            const float fw = 0.21f, fh = PhotoFrameHeight, border = 0.025f;
            var front = new GameObject("Cadre").transform;
            front.SetParent(pivot, false);
            front.localPosition = new Vector3(0f, 0f, 0.03f);
            front.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Deco(front, new Vector3(0f, fh - border * 0.5f, 0f), new Vector3(fw, border, 0.02f), black);
            Deco(front, new Vector3(0f, border * 0.5f, 0f), new Vector3(fw, border, 0.02f), black);
            foreach (float s in new[] { -1f, 1f }) Deco(front, new Vector3(s * (fw - border) * 0.5f, fh * 0.5f, 0f), new Vector3(border, fh, 0.02f), black);
            Deco(front, new Vector3(0f, fh * 0.5f, -0.012f), new Vector3(fw, fh, 0.004f), black);
            var leg = Deco(pivot, new Vector3(0f, fh * 0.4f, -0.05f), new Vector3(0.02f, fh * 0.8f, 0.01f), black);
            leg.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            if (photo == null) return pivot;
            var q = GameArt.Prim(PrimitiveType.Quad, front, new Vector3(0f, fh * 0.5f, 0.0115f), new Vector3(fw - 2f * border, fh - 2f * border, 1f), GameArt.Lit("Photo" + photo.name, Color.white, photo, 0.3f));
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in q.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            return pivot;
        }
        if (photo == null) return pivot;
        var quad = GameArt.Prim(PrimitiveType.Quad, pivot, center, new Vector3(w, h, 1f), GameArt.Lit("Photo" + photo.name, Color.white, photo, 0.3f));
        quad.name = "Photo" + photo.name;
        // Face visible vers 'facing' (+z du support), penchée en arrière comme le cadre.
        quad.transform.localRotation = Quaternion.Euler(lean, 180f, 0f);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return pivot;
    }

    // Porte-photo Meshy (façade vers +z, penché en arrière de 15,5°, chevalet derrière) : son ouverture, mesurée sur le modèle
    // (centre et hauteur en fractions de sa hauteur, largeur en fraction de sa largeur, avancée de la façade à mi-hauteur depuis
    // le milieu de sa profondeur, en fraction de sa hauteur).
    const float PhotoFrameModelYaw = 0f, PhotoFrameLean = 15.5f;
    const float PhotoOpeningCenterY = 0.51f, PhotoOpeningWidth = 0.72f, PhotoOpeningHeight = 0.77f, PhotoOpeningFront = 0.383f;

    // V0.7.34 (Note 01) : l'Affiche du Vestiaire, au fond, à droite de la porte du Bureau (côté penderies), à hauteur des yeux.
    // (Un peu plus loin du mur que les taches noires, qui passeraient devant.)
    static void VestiairePoster(Transform wing)
    {
        float x1 = VestEast, z = VestiaireZ, zs = z - VestWidth * 0.5f;
        float da = z - OfficeDoorWidth * 0.5f;
        Poster(wing, TableauxArt.Affiche, new Vector3(x1, EyeHeight, (da - 0.35f + zs + 0.6f) * 0.5f), Vector3.left, 0.95f, 0.02f);
    }

    // Chien empaillé (Meshy, plinthe comprise) : 0,7 fois la taille d'un personnage, tourné vers la pièce, la gueule entrouverte.
    const float StuffedDogHeight = 0.7f * 1.8f;
    // Gueule, en fractions du modèle (x, z : depuis son centre, rapportés à sa hauteur ; y : depuis le sol).
    static readonly Vector3 DogMouthAt = new Vector3(0f, 0.742f, 0.42f);
    public static Transform DogMouth { get; private set; }

    static void BuildStuffedDog(Transform office, Vector3 at, System.Action<Vector3, Vector3> box)
    {
        var dog = GameArt.SpawnModel("ChienEmpaille", office, StuffedDogHeight);
        if (dog == null) return;
        dog.transform.localPosition = at;
        dog.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        foreach (var c in dog.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        // Collision sous la gueule seulement : la Clef à Molette reste visable.
        float low = StuffedDogHeight * 0.6f;
        box(at + Vector3.up * low * 0.5f, new Vector3(0.95f, low, 0.95f));
        DogMouth = new GameObject("GueuleChien").transform;
        DogMouth.SetParent(dog.transform, false);
        DogMouth.localPosition = DogMouthAt * StuffedDogHeight;
    }

    const float PortraitTilt = 20f, PortraitHeight = 1.25f;

    static void Poster(Transform parent, Texture2D image, Vector3 wallPoint, Vector3 inward, float height, float off = 0.006f)
    {
        if (image == null) return;
        var quad = GameArt.Prim(PrimitiveType.Quad, parent, wallPoint + inward * off, new Vector3(height * ImageAspects.Of(image), height, 1f),
            GameArt.Lit("Affiche_" + image.name, Color.white, image, 0.1f));
        quad.name = "Affiche";
        quad.transform.localRotation = Quaternion.LookRotation(-inward) * Quaternion.Euler(0f, 0f, 1.5f);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Transform Portrait(Transform parent, Vector3 wallPoint, Vector3 inward) =>
        Portrait(parent, wallPoint, inward, Resources.Load<Texture2D>("Art/Decor/PortraitPavlov"), "TableauPavlov", PortraitTilt, PortraitHeight, 0.7f);

    static Transform Portrait(Transform parent, Vector3 wallPoint, Vector3 inward, Texture2D image, string key, float tilt, float height, float inner)
    {
        var pivot = new GameObject(key).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = wallPoint + inward * 0.03f;
        // Face vers la pièce ; vu de face, le haut du tableau part vers la droite.
        pivot.localRotation = Quaternion.LookRotation(inward) * Quaternion.Euler(0f, 0f, tilt);
        var frame = GameArt.SpawnModel("Cadre", pivot, height);
        if (frame == null) return pivot;
        foreach (var c in frame.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        Bounds b = GameArt.LocalBounds(frame.transform);
        if (image != null && b.size.y > 0.01f && image.height > 0)
        {
            // Le cadre prend les proportions de l'image (comme les tableaux du Château).
            float stretch = ImageAspects.Of(image) / (b.size.x / b.size.y);
            Vector3 s = frame.transform.localScale;
            frame.transform.localScale = new Vector3(s.x * stretch, s.y, s.z);
            b = GameArt.LocalBounds(frame.transform);
        }
        // Le cadre accroché par son dos, centré sur le point.
        Bounds inPivot = BoundsIn(pivot, frame);
        frame.transform.localPosition -= new Vector3(inPivot.center.x, inPivot.center.y, inPivot.min.z);
        b = GameArt.LocalBounds(frame.transform);
        Material mat = image != null ? GameArt.Lit(key, Color.white, image, 0.2f) : GameArt.Lit("PortraitSombre", new Color(0.12f, 0.1f, 0.1f), null, 0.2f);
        var quad = GameArt.Prim(PrimitiveType.Quad, frame.transform, new Vector3(b.center.x, b.center.y, b.max.z - 0.02f), new Vector3(b.size.x * inner, b.size.y * inner, 1f), mat);
        quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        return pivot;
    }

    // ---------- Textures ----------

    static Texture2D liftWall, grillTex;

    // Tôle sale blanc cassé, joints verticaux de panneaux, rivets, deux bandes de rouille brun-rouge qui coulent vers le bas.
    static Texture2D LiftWallTexture()
    {
        if (liftWall != null) return liftWall;
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "ToleAscenseur", wrapMode = TextureWrapMode.Repeat };
        var px = new Color32[size * size];
        var rnd = new System.Random(1983);
        float[] bands = { 0.36f, 0.58f };
        var drips = new List<Vector3>();
        for (int k = 0; k < 40; k++) drips.Add(new Vector3((float)rnd.NextDouble() * size, (float)rnd.NextDouble() * 0.9f + 0.1f, 1f + (float)rnd.NextDouble() * 2.5f));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = y / (float)size;
                float grime = Mathf.PerlinNoise(x * 0.03f + 3f, y * 0.03f + 7f) * 0.5f + Mathf.PerlinNoise(x * 0.13f, y * 0.13f + 11f) * 0.25f;
                Color c = Color.Lerp(new Color(0.78f, 0.77f, 0.74f), new Color(0.42f, 0.4f, 0.37f), grime * 0.9f);
                // Plus sale en bas.
                c *= Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(v * 2.2f));
                Color rust = new Color(0.34f, 0.09f, 0.05f);
                foreach (float band in bands)
                {
                    float d = Mathf.Abs(v - band);
                    float edge = 0.02f + Mathf.PerlinNoise(x * 0.08f, band * 40f) * 0.012f;
                    if (d < edge) c = Color.Lerp(c, rust, 0.85f - d / edge * 0.25f);
                    // Coulures sous la bande.
                    foreach (var dr in drips)
                    {
                        if (v > band || v < band - 0.18f * dr.y) continue;
                        float t = (band - v) / (0.18f * dr.y);
                        float wdt = dr.z * (1f - t);
                        if (Mathf.Abs(x - dr.x) < wdt) c = Color.Lerp(c, rust, 0.55f * (1f - t));
                    }
                }
                // Joints de panneaux (4 par tuile) et rivets.
                if (x % 64 < 2) c *= 0.45f;
                if (x % 64 > 5 && x % 64 < 9 && (y % 32) > 13 && (y % 32) < 17) c *= 0.6f;
                px[y * size + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return liftWall = tex;
    }

    // Plafond grillagé : treillis de métal sombre sur un fond noir.
    static Texture2D GrillTexture()
    {
        if (grillTex != null) return grillTex;
        const int size = 128, cell = 16;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "GrillePlafond", wrapMode = TextureWrapMode.Repeat };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool bar = x % cell < 3 || y % cell < 3;
                float n = Mathf.PerlinNoise(x * 0.1f, y * 0.1f);
                px[y * size + x] = bar ? Color.Lerp(new Color(0.42f, 0.4f, 0.36f), new Color(0.25f, 0.2f, 0.15f), n) : new Color(0.03f, 0.03f, 0.03f);
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return grillTex = tex;
    }

    // ---------- Costumes vides et piste de sang ----------

    struct HungCostume { public int skin; public GameObject suit; public Vector3 floor; }
    static readonly List<HungCostume> hung = new List<HungCostume>();
    static Transform costumeRoot, trail;
    static int claimedSeed = -1;

    // (Penderies : à chaque construction du Vestiaire, la liste repart de zéro.)
    static void RegisterCostume(int skin, GameObject suit, Vector3 floorUnder, Transform root)
    {
        if (costumeRoot != root)
        {
            hung.Clear();
            costumeRoot = root;
            trail = null;
            claimedSeed = -1;
        }
        hung.Add(new HungCostume { skin = skin, suit = suit, floor = floorUnder });
    }

    // Chaque joueur, à chaque image : au Bouton Rouge (partie lancée), les costumes des skins choisis disparaissent et la piste de
    // sang se trace ; une nouvelle partie (autre graine) les remet en place. 'skins' n'est lu qu'au moment du tirage.
    public static void SyncCostumes(int seed, bool running, System.Func<ICollection<int>> skins)
    {
        if (costumeRoot == null) return;
        if (claimedSeed != -1 && claimedSeed != seed) ResetCostumes();
        if (!running || claimedSeed != -1) return;
        claimedSeed = seed;
        var taken = skins();
        var gone = new List<HungCostume>();
        foreach (var c in hung)
        {
            if (c.suit == null) continue;
            bool away = taken.Contains(c.skin);
            c.suit.SetActive(!away);
            if (away) gone.Add(c);
        }
        if (gone.Count == 0) return;
        var rnd = new System.Random(seed);
        BloodTrail(gone[rnd.Next(gone.Count)].floor, rnd);
    }

    static void ResetCostumes()
    {
        claimedSeed = -1;
        foreach (var c in hung) if (c.suit != null) c.suit.SetActive(true);
        if (trail != null) Object.Destroy(trail.gameObject);
        trail = null;
    }

    // V0.7.27 (Note 04) : le rouge des gouttes laissées par un joueur blessé (laser).
    static readonly Color TrailBlood = new Color(0.27f, 0.008f, 0.012f, 0.98f);

    // V0.7.27 (Note 04) : seulement des gouttes de sang (comme un joueur qui a percuté un laser), plus aucune empreinte de patte,
    // de tailles toutes différentes, de l'entrée de l'Ascenseur jusque sous le costume, en une courbe douce ; une flaque au bout.
    static void BloodTrail(Vector3 end, System.Random rnd)
    {
        if (costumeRoot == null) return;
        float zn = VestiaireZ + VestWidth * 0.5f;
        end.z += 0.55f;
        // V0.8.5 (Note 04) : la traînée part du centre du sol de l'ascenseur et sort par son entrée.
        trail = BloodPath(costumeRoot, LiftFloorCenter(LiftX, zn), end, rnd, LiftDoorway(LiftX, zn));
    }

    // V0.8.5 (Note 04) : centre du sol de la cabine d'un ascenseur (entrée en 'liftX' sur le mur 'zn') et un point juste devant son
    // entrée, dans la pièce.
    static Vector3 LiftFloorCenter(float liftX, float zn) => new Vector3(liftX, 0f, zn + LiftDepth * 0.5f);
    static Vector3 LiftDoorway(float liftX, float zn) => new Vector3(liftX, 0f, zn - 0.35f);

    // Gouttes de sang de 'start' à 'end' (repère de 'parent', au sol) en une courbe douce, une flaque au bout. V0.8.5 : aussi au
    // Bureau SYM. V0.8.5 (Note 04) : 'via' (facultatif) : la traînée va d'abord tout droit de 'start' à 'via' (de la cabine de
    // l'ascenseur à son entrée), puis en courbe jusqu'à 'end'.
    static Transform BloodPath(Transform parent, Vector3 start, Vector3 end, System.Random rnd, Vector3? via = null)
    {
        Vector3 from = via ?? start;
        Vector3 bend = (from + end) * 0.5f + new Vector3(((float)rnd.NextDouble() - 0.5f) * 2.4f, 0f, 0f);
        var mesh = new MeshBuilder();
        const float lift = 0.012f;
        // Tracé en ligne brisée (le segment droit puis la courbe), parcouru à vitesse constante.
        var path = new System.Collections.Generic.List<Vector3>();
        if (via.HasValue) for (int k = 0; k < 10; k++) path.Add(Vector3.Lerp(start, from, k / 10f));
        for (int k = 0; k <= 40; k++)
        {
            float u = k / 40f;
            path.Add((1f - u) * (1f - u) * from + 2f * (1f - u) * u * bend + u * u * end);
        }
        var along = new float[path.Count];
        for (int k = 1; k < path.Count; k++) along[k] = along[k - 1] + Vector3.Distance(path[k - 1], path[k]);
        float length = along[path.Count - 1];
        Vector3 Point(float t)
        {
            float d = Mathf.Clamp01(t) * length;
            int k = 1;
            while (k < path.Count - 1 && along[k] < d) k++;
            float seg = along[k] - along[k - 1];
            return Vector3.Lerp(path[k - 1], path[k], seg > 1e-5f ? (d - along[k - 1]) / seg : 0f);
        }
        int steps = Mathf.Max(6, Mathf.RoundToInt(length / 0.2f));
        for (int k = 0; k <= steps; k++)
        {
            float t = k / (float)steps;
            Vector3 p = Point(t), ahead = Point(Mathf.Min(1f, t + 0.02f)) - Point(Mathf.Max(0f, t - 0.02f));
            ahead.y = 0f;
            Vector3 fwd = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            // Gouttes de 12 à 55 cm (les petites plus fréquentes), écartées de 12 cm au plus, tournées dans le sens de la marche
            // (la coulure s'étire vers l'avant) ; parfois une gouttelette de plus à côté.
            float r = (float)rnd.NextDouble();
            Vector3 off = side * (float)(rnd.NextDouble() - 0.5) * 0.24f + fwd * (float)(rnd.NextDouble() - 0.5) * 0.1f;
            Vector3 dir = Quaternion.Euler(0f, ((float)rnd.NextDouble() - 0.5f) * 50f, 0f) * fwd;
            Decal(mesh, p + off + Vector3.up * (lift + 0.0002f * (k % 4)), dir, Mathf.Lerp(0.12f, 0.55f, r * r), 1 + rnd.Next(3));
            if (rnd.NextDouble() < 0.3)
            {
                Vector3 off2 = side * (float)(rnd.NextDouble() - 0.5) * 0.4f + fwd * (float)(rnd.NextDouble() - 0.5) * 0.2f;
                Decal(mesh, p + off2 + Vector3.up * (lift + 0.001f), Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f) * fwd,
                    0.06f + (float)rnd.NextDouble() * 0.1f, 1 + rnd.Next(3));
            }
        }
        Decal(mesh, end + Vector3.up * (lift + 0.002f), Vector3.forward, 0.75f, 1);
        var mat = new Material(Shader.Find("Sprites/Default")) { name = "PisteDeSang", mainTexture = BloodMarks.Atlas, color = TrailBlood };
        var go = GameArt.MeshObject("PisteDeSang", parent, mesh.Build("PisteDeSang"), mat);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    static void Decal(MeshBuilder mesh, Vector3 c, Vector3 forward, float size, int cell)
    {
        Vector3 f = forward.normalized * (size * 0.5f), r = Vector3.Cross(Vector3.up, forward).normalized * (size * 0.5f);
        float u0 = cell / (float)BloodMarks.AtlasCells, u1 = (cell + 1) / (float)BloodMarks.AtlasCells;
        mesh.Quad(c - r - f, c - r + f, c + r + f, c + r - f, Vector3.up,
            new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f));
    }
}

// V0.7.26 (Note 09) : néon du Vestiaire, éteint ; de temps en temps, il grésille et clignote un instant (parfois il reste allumé une
// ou deux secondes), puis s'éteint de nouveau.
public class DeadNeon : MonoBehaviour
{
    Light lamp;
    Renderer tube;
    Material lit, dark;
    float baseIntensity, timer, burstEnd;
    bool on, bursting;

    public static void Add((Light light, Renderer tube) neon)
    {
        if (neon.light == null) return;
        var d = neon.light.gameObject.AddComponent<DeadNeon>();
        d.lamp = neon.light;
        d.tube = neon.tube;
        d.baseIntensity = neon.light.intensity;
        d.lit = neon.tube != null ? neon.tube.sharedMaterial : null;
        d.dark = GameArt.Lit("TubeNeonEteint", new Color(0.55f, 0.56f, 0.56f), null, 0.5f);
        d.Set(false);
        d.timer = Random.Range(2f, 9f);
    }

    void Set(bool value)
    {
        on = value;
        lamp.intensity = value ? baseIntensity * Random.Range(0.6f, 1.05f) : 0f;
        lamp.enabled = value;
        if (tube != null) tube.sharedMaterial = value ? lit : dark;
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        if (!bursting)
        {
            // Début d'une rafale de clignotements.
            bursting = true;
            burstEnd = Time.time + Random.Range(0.3f, 1.8f);
            GameAudio.Play3D("neon", transform.position, 0.3f, 12f, 0.2f);
        }
        if (Time.time < burstEnd)
        {
            Set(!on);
            timer = on ? Random.Range(0.03f, 0.2f) : Random.Range(0.04f, 0.25f);
            return;
        }
        // Fin de la rafale : parfois il reste allumé un moment, puis il s'éteint.
        if (!on && Random.value < 0.3f)
        {
            Set(true);
            timer = Random.Range(0.8f, 2.5f);
            burstEnd = Time.time + timer;
            return;
        }
        bursting = false;
        Set(false);
        timer = Random.Range(4f, 14f);
    }
}

// V0.7.26 (Note 10) : plafonnier de l'Ascenseur qui clignote frénétiquement (coupures et rallumages très rapides, intensité inégale).
public class FranticBlink : MonoBehaviour
{
    Light lamp;
    Renderer globe;
    Material on, off;
    float baseIntensity, timer;

    public void Init(Renderer globeRenderer, Material lit, Material unlit)
    {
        lamp = GetComponent<Light>();
        baseIntensity = lamp.intensity;
        globe = globeRenderer;
        on = lit;
        off = unlit;
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        bool lit = Random.value < 0.55f;
        lamp.intensity = lit ? baseIntensity * Random.Range(0.4f, 1.2f) : Random.Range(0f, 0.08f);
        if (globe != null) globe.sharedMaterial = lit ? on : off;
        timer = Random.value < 0.15f ? Random.Range(0.2f, 0.5f) : Random.Range(0.02f, 0.11f);
    }
}
