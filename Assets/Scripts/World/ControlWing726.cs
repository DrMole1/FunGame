using System.Collections.Generic;
using UnityEngine;

// V0.7.26 (chapitre 17.3, Notes 09 à 11) :
// - Ascenseur : murs de tôle sale barrés de bandes de rouille, grille en accordéon qui ferme 20 % de l'entrée, plafond grillagé et
//   plancher de lattes, plafonnier qui clignote frénétiquement, boîtiers électriques (Meshy) à la place du panneau de commande, diode
//   grillagée éteinte (Meshy) à la place de l'indicateur d'étage au-dessus de l'entrée.
// - Bureau L.I.V. : murs de béton gris, plancher de lattes, plinthes du Vestiaire, plafond de béton plus clair, plus de néon : une
//   ampoule qui se balance (celle des Blockhaus), lumière vacillante ; vieux bureau, papiers grisés au sol (Meshy), lampadaire des
//   Blockhaus, portrait de Pavlov dans un cadre du Château, penché de 20° vers la droite (V0.7.27 : derrière le bureau, face à la porte).
// - Vestiaire : néons éteints, qui clignotent par moments (DeadNeon). Au Bouton Rouge, les costumes vides des skins choisis par les
//   joueurs disparaissent, et une piste de sang va de l'Ascenseur jusque sous l'un d'eux (même tirage chez tous : graine de la partie).
public static partial class ControlWing
{
    // ---------- Ascenseur ----------

    static void BuildLift(Transform parent, System.Action<Vector3, Vector3> box, float zn)
    {
        var lift = new GameObject("Ascenseur").transform;
        lift.SetParent(parent, false);
        float x = LiftX, w = LiftWidth * 0.5f, z0 = zn, z1 = zn + LiftDepth, h = LiftHeight;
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

        // Boîtiers électriques : dans la cabine (à la place du panneau de commande arraché) et sur le palier, à droite de l'entrée.
        WallModel("BoitierAscenseur", lift, new Vector3(x + w, 1.25f, z0 + 0.7f), Vector3.left, 0.55f, Quaternion.identity);
        WallModel("BoitierAscenseur", lift, new Vector3(x + o + 0.55f, 1.3f, z0), Vector3.back, 0.45f, Quaternion.identity);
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
    }

    const float GateClosed = 0.2f, FrameDepth = 0.04f;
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
        if (bulb != null) bulb.IgnoreCurfew = true;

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
        Material wood = GameArt.Lit("BureauBois", new Color(0.32f, 0.2f, 0.11f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.3f);
        Material metal = GameArt.Lit("BureauMetal", new Color(0.36f, 0.39f, 0.38f), null, 0.5f);
        var chair = new GameObject("Chaise").transform;
        chair.SetParent(office, false);
        chair.localPosition = new Vector3(dx + 1f, 0f, z - 0.1f);
        chair.localRotation = Quaternion.Euler(0f, -110f, 0f);
        Deco(chair, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.05f, 0.45f), wood);
        Deco(chair, new Vector3(0f, 0.75f, -0.2f), new Vector3(0.45f, 0.55f, 0.04f), wood);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Deco(chair, new Vector3(sx * 0.19f, 0.22f, sz * 0.19f), new Vector3(0.04f, 0.45f, 0.04f), metal);
        // Casier à trois portes (celui du Vestiaire, en décor : portes fixes, celle du milieu entrouverte) contre le mur nord, son dos
        // juste devant la plinthe (avant : un classeur fait de deux cubes).
        Lockers.Build(office, new Vector3(x0 + OfficeLockerX, 0f, zn - 0.12f - 0.01f - Lockers.Depth), Vector3.back, box, -1, OfficeLockerAjar);

        // Lampadaire des Blockhaus, dans l'angle nord-est, sa lumière chaude sous l'abat-jour.
        var lamp = GameArt.SpawnModelFloor("Luminaire", office, 1.7f);
        if (lamp != null)
        {
            lamp.transform.localPosition = new Vector3(x1 - 0.55f, 0f, zn - 0.55f);
            lamp.transform.localRotation = Quaternion.Euler(0f, 200f, 0f);
            foreach (var c in lamp.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            box(new Vector3(x1 - 0.55f, 0.85f, zn - 0.55f), new Vector3(0.4f, 1.7f, 0.4f));
            var l = new GameObject("LumiereLampadaire").AddComponent<Light>();
            l.transform.SetParent(lamp.transform, false);
            l.transform.localPosition = Vector3.up * (GameArt.LocalBounds(lamp.transform).size.y * 0.8f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.86f, 0.66f);
            l.intensity = 0.55f;
            l.range = 4.5f;
            l.shadows = LightShadows.None;
        }

        // V0.7.31 (17.3) : chien empaillé sur sa plinthe noire, dans l'angle derrière le bureau (en face du lampadaire).
        BuildStuffedDog(office, new Vector3(x1 - 0.86f, 0f, zs + 0.86f), box);

        // V0.7.27 (Note 13) : feuilles A4 grisées, cinq fois plus nombreuses, au sol et sur le bureau ; elles s'envolent quand on
        // passe dessus (avant : 4 tas de papiers Meshy). Pas sous le bureau, la chaise, le casier ni le lampadaire.
        var avoid = new List<Rect>
        {
            new Rect(chair.localPosition.x - 0.35f, chair.localPosition.z - 0.35f, 0.7f, 0.7f),
            new Rect(x0 + OfficeLockerX - 1f, zn - 0.8f, 2f, 0.8f),
            new Rect(x1 - 0.85f, zn - 0.85f, 0.85f, 0.85f),
            new Rect(x1 - 1.4f, zs, 1.4f, 1.4f),
        };
        if (desk != null) avoid.Add(new Rect(deskBounds.min.x - 0.05f, deskBounds.min.z - 0.05f, deskBounds.size.x + 0.1f, deskBounds.size.z + 0.1f));
        ScatterSheets(office, new Rect(x0, zs, x1 - x0, zn - zs), deskBounds, avoid, rnd);

        // Portrait de Pavlov dans un cadre du Château, penché de 20° vers la droite. V0.7.27 (Note 10) : derrière le bureau, sur le
        // mur du fond, en face de la porte (avant : au mur sud).
        FallingPortrait.Attach(Portrait(office, new Vector3(x1, 1.75f, z), Vector3.left), GameSession.LivDoorPushed);

        // V0.7.32 (Note 02) : affiche Bureau_LIV_01 (à même le mur) et diplôme Bureau_LIV_02 (encadré), au mur sud.
        Poster(office, TableauxArt.Bureau01, new Vector3(cx - 1.2f, 1.75f, zs), Vector3.forward, 1.3f);
        Portrait(office, new Vector3(cx + 0.6f, 1.75f, zs), Vector3.forward, TableauxArt.Bureau02, "TableauDiplome", 0f, 1f, 0.8f);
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

    static void Poster(Transform parent, Texture2D image, Vector3 wallPoint, Vector3 inward, float height)
    {
        if (image == null) return;
        var quad = GameArt.Prim(PrimitiveType.Quad, parent, wallPoint + inward * 0.006f, new Vector3(height * image.width / image.height, height, 1f),
            GameArt.Lit("AfficheBureau", Color.white, image, 0.1f));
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
            float stretch = (float)image.width / image.height / (b.size.x / b.size.y);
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
        Vector3 start = new Vector3(LiftX + 0.15f, 0f, zn - 0.35f);
        end.z += 0.55f;
        Vector3 bend = (start + end) * 0.5f + new Vector3(((float)rnd.NextDouble() - 0.5f) * 2.4f, 0f, 0f);
        var mesh = new MeshBuilder();
        const float lift = 0.012f;
        Vector3 Point(float t) => (1f - t) * (1f - t) * start + 2f * (1f - t) * t * bend + t * t * end;
        float length = 0f;
        Vector3 prev = start;
        for (int k = 1; k <= 40; k++) { Vector3 p = Point(k / 40f); length += Vector3.Distance(prev, p); prev = p; }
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
        var go = GameArt.MeshObject("PisteDeSang", costumeRoot, mesh.Build("PisteDeSang"), mat);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail = go.transform;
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
