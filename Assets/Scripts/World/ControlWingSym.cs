using System.Collections.Generic;
using UnityEngine;

// V0.8.2 (17.3) : le Bureau SYM. On y arrive depuis la boîte vide de Rasput, dans le Hub 0 (GameSession.FallIntoRasputBox) : V0.8.6,
// après la chute dans le noir, un toboggan qui débouche par le mur ouest, près de l'angle sud-ouest (avant : un trou du plafond).
// 4,5 m de haut, 7,5 m de large, 11 m de long (V0.8.5 ; avant : 9 x 14 m) ; mêmes murs, plinthes, sol et plafond que le Bureau L.I.V. (schéma du GDD : la porte
// fermée sur le petit côté est, l'ascenseur sur le grand côté nord, vers l'est, la table ronde au milieu, l'arrivée dans l'angle
// sud-ouest). La porte, identique à celle du Bureau L.I.V., reste fermée : son écriteau ocre, "SYM", est dehors, où il n'y a que le
// noir. L'ascenseur est celui du Vestiaire ; le boîtier de sa cabine fume (fumée des rouages de La Tour), une barre de fer le
// transperce. Retirer la barre (objet interactif) éteint peu à peu la fumée et active les deux ascenseurs : leurs boîtiers mènent
// alors de l'un à l'autre (GameSession.UseLiftBox).
// Construit avec l'aile secrète, à l'écart, dans le repère de la Control Room (sud du Hub 1, hors du labyrinthe).
public static partial class ControlWing
{
    const float SymLength = 11f, SymWidth = 7.5f, SymHeight = 4.5f;
    // À l'écart du Bureau L.I.V. : rien ne se voit de l'un à l'autre.
    static float SymWest => WingEast + 16f;
    static float SymEast => SymWest + SymLength;
    static float SymZ => VestiaireZ;
    // Schéma : l'ascenseur aux deux tiers du mur nord, vers l'est ; la croix verte près de l'angle sud-ouest.
    static float SymLiftX => SymWest + SymLength * 0.69f;
    // Arrivée (devant la bouche du toboggan), à 1,75 m des murs ouest et sud.
    static readonly Vector2 SymLandingAt = new Vector2(1.75f, 1.75f);

    static Transform symRoot;

    // Point d'arrivée de la chute (hauteur du personnage) et son orientation, tournée vers la table.
    public static Vector3 SymLanding => symRoot != null ? symRoot.TransformPoint(new Vector3(SymWest + SymLandingAt.x, 0.95f, SymZ - SymWidth * 0.5f + SymLandingAt.y)) : Vector3.zero;
    // V0.8.6 : le toboggan de l'arrivée (celui des salles de l'Échiquier). Il part du noir, à l'ouest du Bureau, descend, puis file à
    // l'horizontale et traverse le mur ouest ; sa bouche dépasse un peu dans la pièce. Le joueur qui tombe de la boîte de Rasput y
    // est placé à l'entrée et le descend (GameSession.FallToSym) ; il ressort à 'SymLanding'.
    // Hauteur de l'axe (le tuyau reste au-dessus du sol), longueur de la bouche dans la pièce, puis du tronçon horizontal hors de la
    // pièce, recul et hauteur du départ (par rapport au mur et au sol).
    const float SymSlideAxis = Toboggan.Radius + 0.08f, SymSlideMouth = 0.45f, SymSlideFlat = 2.5f, SymSlideBack = 11f, SymSlideDrop = 6f;
    // Trou rond du mur ouest, entre la paroi intérieure (0,92 x rayon) et la paroi extérieure du tuyau : son bord reste caché.
    const float SymWallHoleRadius = Toboggan.Radius * 0.96f, SymWallHoleCell = 0.02f;
    static List<Vector3> symSlideLocal;
    static Toboggan symSlideWorld;
    static Matrix4x4 symSlideMatrix;

    // Le toboggan dans le repère du monde (recalculé si l'aile a bougé).
    public static Toboggan SymSlide
    {
        get
        {
            if (symRoot == null || symSlideLocal == null) return null;
            if (symSlideWorld == null || symSlideMatrix != symRoot.localToWorldMatrix)
            {
                symSlideMatrix = symRoot.localToWorldMatrix;
                var path = new List<Vector3>(symSlideLocal.Count);
                foreach (var q in symSlideLocal) path.Add(symRoot.TransformPoint(q));
                symSlideWorld = new Toboggan(path, SymLanding);
            }
            return symSlideWorld;
        }
    }

    // Trajet (repère de l'aile) : une courbe douce du départ jusqu'au tronçon horizontal, puis droit à travers le mur.
    static List<Vector3> SymSlidePath(float x0, float zl)
    {
        var path = new List<Vector3>();
        Vector3 start = new Vector3(x0 - SymSlideBack, SymSlideAxis + SymSlideDrop, zl);
        Vector3 flat = new Vector3(x0 - SymSlideFlat, SymSlideAxis, zl);
        float span = flat.x - start.x;
        Vector3 c1 = start + new Vector3(span * 0.35f, -SymSlideDrop * 0.15f, 0f), c2 = flat - new Vector3(span * 0.45f, 0f, 0f);
        const int samples = 30;
        for (int k = 0; k <= samples; k++)
        {
            float t = k / (float)samples, u = 1f - t;
            path.Add(u * u * u * start + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * flat);
        }
        for (float x = flat.x + 0.5f; x < x0 + SymSlideMouth - 0.01f; x += 0.5f) path.Add(new Vector3(x, SymSlideAxis, zl));
        path.Add(new Vector3(x0 + SymSlideMouth, SymSlideAxis, zl));
        return path;
    }

    public static float SymLandingYaw
    {
        get
        {
            Vector3 to = new Vector3(SymLength * 0.5f - SymLandingAt.x, 0f, SymWidth * 0.5f - SymLandingAt.y);
            return (symRoot != null ? symRoot.eulerAngles.y : 0f) + Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        }
    }

    // Le point (monde) est-il dans le Bureau SYM ou son ascenseur ?
    public static bool InSymOffice(Vector3 world)
    {
        if (symRoot == null) return false;
        Vector3 p = symRoot.InverseTransformPoint(world);
        return p.x > SymWest - 0.5f && p.x < SymEast + 0.5f && p.z > SymZ - SymWidth * 0.5f - 0.5f && p.z < SymZ + SymWidth * 0.5f + LiftDepth + 0.5f
            && p.y > -2f && p.y < SymHeight + 1f;
    }

    // V0.8.6 (14) : Ambiance_Secret se joue dans le Vestiaire, ses deux ascenseurs (celui du Vestiaire, celui du Bureau SYM), le
    // Bureau L.I.V. et le Bureau SYM (repère de la Control Room ; un peu de marge pour les murs).
    public static bool InSecretMusic(Vector3 world)
    {
        if (symRoot == null) return false;
        if (InSymOffice(world)) return true;
        Vector3 p = symRoot.InverseTransformPoint(world);
        if (p.y < -2f || p.y > VestHeight + 1f) return false;
        float z = VestiaireZ, hw = VestWidth * 0.5f;
        // Vestiaire, puis le Bureau L.I.V. au bout (à l'est), puis la cabine de l'ascenseur (au nord).
        if (p.x > VestWest - 0.1f && p.x < VestEast + 0.3f && Mathf.Abs(p.z - z) < hw + 0.3f) return true;
        if (p.x >= VestEast && p.x < WingEast + 0.5f && Mathf.Abs(p.z - z) < OfficeWidth * 0.5f + 0.5f) return true;
        return Mathf.Abs(p.x - LiftX) < LiftWidth * 0.5f + 0.5f && p.z > z + hw && p.z < z + hw + LiftDepth + 0.6f;
    }

    static void BuildSymOffice(Transform parent, System.Action<Vector3, Vector3> box)
    {
        symRoot = parent;
        var office = new GameObject("BureauSYM").transform;
        office.SetParent(parent, false);
        float x0 = SymWest, x1 = SymEast, z = SymZ, hw = SymWidth * 0.5f, h = SymHeight;
        float zs = z - hw, zn = z + hw, cx = (x0 + x1) * 0.5f;
        // Mêmes matériaux que le Bureau L.I.V.
        Material wallMat = GameArt.Lit("BureauBetonGris", new Color(0.44f, 0.44f, 0.43f), GameArt.Noise("concrete", 128, 0.8f, 0.25f, 31), 0.1f);
        Material ceilMat = GameArt.Lit("BureauPlafondClair", new Color(0.62f, 0.62f, 0.6f), GameArt.Noise("concrete", 128, 0.85f, 0.2f, 37), 0.05f);
        // V0.8.6 : plafond plein (avant : percé du trou rond de la chute, au-dessus de l'arrivée).
        var ceil = new Mesh2();
        ceil.Quad(new Vector3(x0, h, zn), new Vector3(x1, h, zn), new Vector3(x1, h, zs), new Vector3(x0, h, zs), 0.5f);
        var walls = new Mesh2();
        // Ouest : percé du trou rond du toboggan (cellules fines autour du trou seulement).
        float zl = zs + SymLandingAt.y;
        walls.PlateWithHole(new Vector3(x0, 0f, zl), Vector3.forward, Vector3.up, zs - zl, zn - zl, 0f, h,
            (x, y) => x * x + (y - SymSlideAxis) * (y - SymSlideAxis) < SymWallHoleRadius * SymWallHoleRadius, SymWallHoleCell, 0f,
            Toboggan.Radius + 0.1f, SymSlideAxis + Toboggan.Radius + 0.1f);
        walls.Quad(new Vector3(x0, 0f, zs), new Vector3(x1, 0f, zs), new Vector3(x1, h, zs), new Vector3(x0, h, zs), 0.5f);
        // Nord : l'entrée de l'ascenseur ; est : la porte (fermée).
        walls.PlateWithHole(new Vector3(SymLiftX, 0f, zn), Vector3.right, Vector3.up, x0 - SymLiftX, x1 - SymLiftX, 0f, h,
            (x, y) => Mathf.Abs(x) < LiftOpening * 0.5f && y < LiftDoorHeight, 0.05f, 0f, 1.4f, 2.5f);
        walls.PlateWithHole(new Vector3(x1, 0f, z), Vector3.forward, Vector3.up, -hw, hw, 0f, h,
            (x, y) => Mathf.Abs(x) < OfficeDoorWidth * 0.5f && y < OfficeDoorHeight, 0.05f, 0f, 1f, 2.5f);
        WornFloor(office, "SolBureau", new Vector3(x0, 0f, zs), Vector3.forward, Vector3.right, SymWidth, SymLength, 1952);
        // Sous le plancher, du noir : les jours entre les lattes ne laissent pas voir le ciel.
        var under = new Mesh2();
        under.Quad(new Vector3(x0, -0.01f, zs), new Vector3(x1, -0.01f, zs), new Vector3(x1, -0.01f, zn), new Vector3(x0, -0.01f, zn), 0.5f);
        GameArt.MeshObject("SousPlancher", office, under.Build("SousPlancherSYM"), GameArt.Unlit("NoirDehors", Color.black));
        GameArt.MeshObject("PlafondBureau", office, ceil.Build("PlafondBureauSYM"), ceilMat);
        GameArt.MeshObject("MursBureau", office, walls.Build("MursBureauSYM"), wallMat);
        box(new Vector3(cx, -0.5f, z), new Vector3(SymLength + 0.6f, 1f, SymWidth + 0.6f));
        // Dalle du plafond, pleine (V0.8.6).
        box(new Vector3(cx, h + 0.5f, z), new Vector3(SymLength + 0.6f, 1f, SymWidth + 0.6f));
        // V0.8.6 : le toboggan de l'arrivée, à travers le mur ouest.
        symSlideLocal = SymSlidePath(x0, zl);
        symSlideWorld = null;
        new Toboggan(symSlideLocal, new Vector3(x0 + SymLandingAt.x, 0.95f, zl)).Build(office, GameArt.CheckerWall);
        box(new Vector3(x0 - 0.15f, h * 0.5f, z), new Vector3(0.3f, h, SymWidth));
        box(new Vector3(x1 + 0.15f, h * 0.5f, z), new Vector3(0.3f, h, SymWidth));
        box(new Vector3(cx, h * 0.5f, zs - 0.15f), new Vector3(SymLength, h, 0.3f));
        float la = SymLiftX - LiftOpening * 0.5f, lb = SymLiftX + LiftOpening * 0.5f;
        box(new Vector3((x0 + la) * 0.5f, h * 0.5f, zn + 0.15f), new Vector3(la - x0, h, 0.3f));
        box(new Vector3((lb + x1) * 0.5f, h * 0.5f, zn + 0.15f), new Vector3(x1 - lb, h, 0.3f));
        box(new Vector3(SymLiftX, (LiftDoorHeight + h) * 0.5f, zn + 0.15f), new Vector3(LiftOpening, h - LiftDoorHeight, 0.3f));

        // Plinthes (celles du Bureau L.I.V.), ni sous la porte ni devant l'ascenseur.
        Material plinth = GameArt.Lit("PlintheVestiaire", new Color(0.42f, 0.42f, 0.41f), GameArt.Noise("concrete", 128, 0.8f, 0.2f, 17), 0.08f);
        const float ph = 0.3f, pr = 0.12f;
        void RunX(float a, float b, float wz, float inward)
        {
            if (b - a > 0.05f) Deco(office, new Vector3((a + b) * 0.5f, ph * 0.5f, wz + inward * pr * 0.5f), new Vector3(b - a, ph, pr), plinth);
        }
        void RunZ(float a, float b, float wx, float inward)
        {
            if (b - a > 0.05f) Deco(office, new Vector3(wx + inward * pr * 0.5f, ph * 0.5f, (a + b) * 0.5f), new Vector3(pr, ph, b - a), plinth);
        }
        RunX(x0, x1, zs, 1f);
        RunX(x0, la - LiftPlinthTuck, zn, -1f);
        RunX(lb + LiftPlinthTuck, x1, zn, -1f);
        // Ouest : pas devant la bouche du toboggan.
        RunZ(zs + pr, zl - Toboggan.Radius - 0.02f, x0, 1f);
        RunZ(zl + Toboggan.Radius + 0.02f, zn - pr, x0, 1f);
        float da = z - OfficeDoorWidth * 0.5f, db = z + OfficeDoorWidth * 0.5f;
        RunZ(zs + pr, da, x1, -1f);
        RunZ(db, zn - pr, x1, -1f);

        // Porte fermée, identique à celle du Bureau L.I.V. (charnière au sud, écriteau "SYM" dehors), dans son encadrement noir. Derrière
        // sa fenêtre, le noir.
        var frame = new GameObject("PorteBureau").transform;
        frame.SetParent(office, false);
        frame.localPosition = new Vector3(x1 + 0.15f, 0f, z);
        frame.localRotation = Quaternion.Euler(0f, -90f, 0f);
        DoorFrame.Inset(frame, Vector3.zero, OfficeDoorWidth * 0.5f, OfficeDoorHeight, 0.06f, 0.32f);
        LivDoor.CreateClosed(office, new Vector3(x1 - 0.03f, 0f, z - OfficeDoorWidth * 0.5f + 0.04f), 180f, OfficeDoorWidth - 0.1f, OfficeDoorHeight - 0.04f, "SYM");
        var night = Deco(office, new Vector3(x1 + 0.34f, OfficeDoorHeight * 0.5f, z), new Vector3(0.02f, OfficeDoorHeight + 0.1f, OfficeDoorWidth + 0.1f),
            GameArt.Unlit("NoirDehors", Color.black));
        Object.Destroy(night.GetComponent<Collider>());

        // L'ascenseur, identique à celui du Vestiaire : son boîtier fume, transpercé par une barre de fer.
        LiftBox cabin = BuildLift(office, box, zn, SymLiftX, LiftBox.Sym);
        if (cabin != null) IronBar.Create(cabin);

        // V0.8.5 (18, Note 05) : mobilier du Bureau SYM (modèles Meshy ; avant : une table ronde en bois au milieu).
        FurnishSym(office, box, x0, x1, zs, zn, z, cx, h);

        // Une ampoule nue au-dessus de la table (comme au Bureau L.I.V.).
        var bulb = WorldBuilder.AddBulb(office, office.TransformPoint(new Vector3(cx, h, z)), new System.Random(1952), true);
        if (bulb != null) bulb.IgnoreCurfew = true;
    }

    // V0.8.5 : morceaux de verre (Resources/Art/Verre, découpés du modèle Meshy MorceauxVerre) : 2 sur la table, les autres au sol,
    // tirés au hasard dans le cercle (pas sous la table ni sous la chaise), à plat, tournés au hasard. Graine fixe : le même décor
    // chez tous.
    static void ScatterGlass(Transform office, Bounds table, Vector3 center, Vector3 chair, System.Random rnd)
    {
        var meshes = new List<Mesh>();
        foreach (var m in Resources.LoadAll<Mesh>("Art/Verre")) if (m.name.StartsWith("Morceau_")) meshes.Add(m);
        if (meshes.Count == 0) return;
        meshes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var mat = Resources.Load<Material>("Art/MorceauxVerre");
        var holder = new GameObject("MorceauxVerre").transform;
        holder.SetParent(office, false);
        float R = SymGlassDiameter * 0.5f;
        float Rand() => (float)rnd.NextDouble();
        void Place(Mesh mesh, Vector3 at)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, Rand() * 360f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // Sur la table : deux morceaux moyens (ni le plus gros, ni des miettes). V0.8.5 : au bord ouest du plateau, du côté des morceaux
        // tombés au sol (avant : n'importe où sur le plateau, loin des bords) ; tout le morceau reste sur le plateau, quelle que soit sa
        // rotation, et les deux sont écartés l'un de l'autre dans la largeur de la table.
        int onTable = Mathf.Min(SymGlassOnTable, meshes.Count);
        for (int i = 0; i < onTable; i++)
        {
            int pick = Mathf.Min(meshes.Count - 1, 2 + i * 3);
            Mesh m = meshes[pick];
            meshes.RemoveAt(pick);
            Bounds mb = m.bounds;
            float reach = new Vector2(Mathf.Max(Mathf.Abs(mb.min.x), Mathf.Abs(mb.max.x)), Mathf.Max(Mathf.Abs(mb.min.z), Mathf.Abs(mb.max.z))).magnitude;
            float x = table.min.x + reach + SymGlassEdgeGap + Rand() * 0.04f;
            float slot = onTable > 1 ? (i + 0.5f) / onTable : 0.5f;
            float z = Mathf.Lerp(table.min.z + reach + 0.05f, table.max.z - reach - 0.05f, Mathf.Clamp01(slot + (Rand() - 0.5f) * 0.2f));
            Place(m, new Vector3(x, table.max.y + 0.002f, z));
        }
        Bounds keepOut = table;
        keepOut.Expand(new Vector3(0.1f, 10f, 0.1f));
        foreach (var m in meshes)
        {
            Vector3 at = center;
            for (int tries = 0; tries < 12; tries++)
            {
                float a = Rand() * Mathf.PI * 2f, d = R * Mathf.Sqrt(Rand());
                at = center + new Vector3(Mathf.Cos(a) * d, SymGlassLift, Mathf.Sin(a) * d);
                Vector3 flat = new Vector3(at.x - chair.x, 0f, at.z - chair.z);
                if (!keepOut.Contains(new Vector3(at.x, keepOut.center.y, at.z)) && flat.magnitude > 0.35f) break;
            }
            Place(m, at);
        }
    }

    // V0.8.6 (17.4, S7) : où l'hôte pose la Lettre LIV (sur une commode du Bureau SYM).
    public static Transform LetterSpot { get; private set; }
    // V0.8.8 (19, Note 13) : place de la Clef à Molette posée sur l'établi sud, à côté du robot (GameSession.PlaceSymWrench).
    public static Transform WrenchSpot { get; private set; }
    // V0.8.8 (19, Note 01) : l'image Work_In_Progress (écriture noire, fond transparent) au mur sud, à gauche du robot vu de la
    // pièce, à hauteur de sa tête ; la Clef à Molette sur l'établi, du même côté.
    // V0.8.8 : image agrandie de 50 % (0,62 -> 0,93 m de large) ; la Clef à Molette au bout est de l'établi, dans le sens de sa
    // profondeur, hors de la boîte de collision du robot (qui la cachait au regard : on ne pouvait pas la ramasser).
    const float SymWipWidth = 0.93f, SymWipFromRobot = 0.72f, SymWipAboveBench = 0.62f, SymWrenchFromEnd = 0.25f, SymWrenchYaw = 90f;

    static void WipNote(Transform office, Vector3 wallPoint)
    {
        Texture2D image = TableauxArt.WorkInProgress;
        if (image == null || image.width <= 0) return;
        var mat = new Material(Shader.Find("Sprites/Default")) { name = "WorkInProgress", mainTexture = image };
        var quad = GameArt.Prim(PrimitiveType.Quad, office, wallPoint, new Vector3(SymWipWidth, SymWipWidth / ImageAspects.Of(image), 1f), mat);
        quad.name = "WorkInProgress";
        // Face vers la pièce (+Z) : lisible depuis le Bureau, légèrement de travers.
        quad.transform.localRotation = Quaternion.Euler(0f, 180f, -2f);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // V0.8.6 (19, Note 02) : deux bougies du Château, du même modèle (la bougie seule en cire blanche, Bougie07), allumées, de part et
    // d'autre du porte-photo et tout près de lui. 'right' : direction gauche-droite du cadre ; 'halfWidth' : sa demi-largeur.
    // V0.8.7 (19, Note 01) : bougies deux fois plus grandes (avant : 0,2 m).
    const float SymCandleSize = 0.4f, SymCandleGap = 0.05f;
    const int SymCandleModel = 6;
    static void SymCandles(Transform office, Vector3 center, Vector3 right, float halfWidth, System.Random rnd)
    {
        foreach (float side in new[] { -1f, 1f })
        {
            var holder = new GameObject("BougieSYM").transform;
            holder.SetParent(office, false);
            holder.localPosition = center + right * side * (halfWidth + SymCandleGap);
            holder.localRotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
            var candle = CandleArt.Spawn(holder, SymCandleModel, SymCandleSize, Color.white, true, rnd);
            // Le pied de la bougie (sa coupelle) ne touche pas le cadre.
            Bounds cb = BoundsIn(office, candle);
            float reach = Mathf.Max(cb.extents.x, cb.extents.z);
            holder.localPosition += right * side * reach;
            CandleArt.Settle(candle);
        }
    }

    // V0.8.6 (19, Note 03) : robot (Meshy, Resources/Art/Robot), haut de la moitié d'un personnage, inanimé (aucun script) ; on ne
    // passe pas au travers. Debout sur l'établi sud, adossé au mur : les pieds sur le plateau, penché en arrière jusqu'à ce que sa
    // tête touche le mur, le regard tourné un peu vers sa droite. L'inclinaison est cherchée pour que ses pieds tombent au milieu de
    // la profondeur de l'établi.
    const float RobotHeight = 0.5f * 1.8f, RobotLookRight = 18f, RobotWallGap = 0.005f;
    // V0.8.6 (19, Note 01) : sans ses deux pieds pyramidaux. Ce sont les seules parties du modèle sous le bas du corps (29,5 % de sa
    // hauteur) : leurs sommets y sont remontés (copie du maillage). Aplaties contre le dessous du corps, les pointes le referment, sans
    // trou ; il tient alors sur le bas de son corps.
    const float RobotFeetTop = 0.295f;

    static void RemoveRobotFeet(Transform pivot, GameObject robot)
    {
        var filters = robot.GetComponentsInChildren<MeshFilter>();
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var mf in filters)
        {
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            foreach (var v in mf.sharedMesh.vertices)
            {
                float y = pivot.InverseTransformPoint(mf.transform.TransformPoint(v)).y;
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
        }
        float cut = minY + (maxY - minY) * RobotFeetTop;
        foreach (var mf in filters)
        {
            Mesh mesh = Object.Instantiate(mf.sharedMesh);
            mesh.name = mf.sharedMesh.name + "_SansPieds";
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = pivot.InverseTransformPoint(mf.transform.TransformPoint(vertices[i]));
                if (p.y >= cut) continue;
                p.y = cut;
                vertices[i] = mf.transform.InverseTransformPoint(pivot.TransformPoint(p));
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
        }
    }

    static void RobotOnBench(Transform office, Bounds bench, float wallZ, System.Action<Vector3, Vector3> box)
    {
        var pivot = new GameObject("RobotSYM").transform;
        pivot.SetParent(office, false);
        var robot = GameArt.SpawnModel("Robot", pivot, RobotHeight);
        if (robot == null) return;
        foreach (var c in robot.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        RemoveRobotFeet(pivot, robot);
        float x = bench.center.x - 0.25f, wall = wallZ + RobotWallGap;
        // Sommets du modèle (un sur quelques-uns), dans le repère du support encore droit : chaque essai ne fait que les tourner.
        var points = new List<Vector3>();
        foreach (var mf in robot.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) continue;
            Vector3[] vertices = mesh.vertices;
            int stride = Mathf.Max(1, vertices.Length / 4000);
            for (int i = 0; i < vertices.Length; i += stride) points.Add(pivot.InverseTransformPoint(mf.transform.TransformPoint(vertices[i])));
        }
        float baseY = float.MaxValue;
        foreach (var p in points) baseY = Mathf.Min(baseY, p.y);
        // Debout (face +Z du modèle vers la pièce), tourné vers sa droite (+X), penché en arrière de 'tilt' degrés ; posé sur le plateau,
        // l'arrière de la tête contre le mur. Renvoie la profondeur (z) de ses pieds, une fois posé.
        float Place(float tilt)
        {
            Quaternion r = Quaternion.Euler(-tilt, 0f, 0f) * Quaternion.Euler(0f, RobotLookRight, 0f);
            pivot.localRotation = r;
            if (points.Count == 0)
            {
                Bounds b = BoundsIn(office, robot);
                pivot.localPosition += new Vector3(x - b.center.x, bench.max.y - b.min.y + 0.003f, wall - b.min.z);
                return b.center.z;
            }
            float minY = float.MaxValue, minZ = float.MaxValue, minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in points)
            {
                Vector3 q = r * p;
                minY = Mathf.Min(minY, q.y);
                minZ = Mathf.Min(minZ, q.z);
                minX = Mathf.Min(minX, q.x);
                maxX = Mathf.Max(maxX, q.x);
            }
            // V0.8.6 : la profondeur du milieu du dessous du corps (sans les pieds, la base est plate).
            float sum = 0f;
            int count = 0;
            foreach (var p in points)
            {
                if (p.y > baseY + 0.02f) continue;
                sum += (r * p).z;
                count++;
            }
            Vector3 offset = new Vector3(x - (minX + maxX) * 0.5f, bench.max.y + 0.003f - minY, wall - minZ);
            pivot.localPosition = offset;
            return offset.z + (count > 0 ? sum / count : 0f);
        }
        float target = bench.center.z, best = 0f, bestError = float.MaxValue;
        for (float tilt = 2f; tilt <= 50f; tilt += 1f)
        {
            float error = Mathf.Abs(Place(tilt) - target);
            if (error < bestError) { bestError = error; best = tilt; }
        }
        Place(best);
        Bounds placed = BoundsIn(office, robot);
        // V0.8.8 : collision réduite au corps du robot, contre le mur. La boîte de tout le modèle (ailes, tête penchée) avançait de
        // 1 m sur l'établi : vide en grande partie, elle arrêtait le regard et cachait la Clef à Molette posée à côté.
        Vector3 size = Vector3.Scale(placed.size, new Vector3(RobotBoxWidth, 1f, RobotBoxDepth));
        box(new Vector3(placed.center.x, placed.center.y, placed.min.z + size.z * 0.5f), size);
    }

    const float RobotBoxWidth = 0.7f, RobotBoxDepth = 0.55f;

    // V0.8.9 (19, Note 02) : place de la Peluche Lapin sur la commode de la photo d'Anastasia.
    public static Transform RabbitSpot { get; private set; }
    const float SymRabbitFromEnd = 0.1f, SymRabbitFromFront = 0.16f;
    // V0.8.9 (19, Note 01) : Photo_SYM au mur sud (position depuis le mur ouest, hauteur de l'image).
    const float SymPhotoWallX = 9.2f, SymPhotoWallHeight = 0.9f;

    // V0.8.9 (19, Note 04) : échiquier usé (l'image du GDD, Resources/Art/Decor/Echiquier_BaseColor, sur un plateau de bois), posé à
    // plat sur la table centrale, côté est. Dessus, sur des cases tirées au hasard : un pion noir, une tour, une dame, un roi, un
    // cavalier et un fou blancs (les modèles des pièces d'échecs décoratives, à l'échelle d'un vrai jeu). Décor : on ne les prend pas.
    const float SymBoardSize = 0.5f, SymBoardThickness = 0.025f, SymBoardBorder = 0.012f, SymBoardFromCenter = 0.22f;
    static readonly (string model, float height, bool white)[] SymChessPieces =
    {
        ("Pawn", 0.07f, false), ("Rook", 0.08f, true), ("Queen", 0.115f, true), ("King", 0.13f, true), ("Knight", 0.09f, true), ("Bishop", 0.1f, true),
    };

    static Bounds SymChessboard(Transform office, Bounds table, System.Random rnd)
    {
        var holder = new GameObject("Echiquier").transform;
        holder.SetParent(office, false);
        holder.localPosition = new Vector3(table.center.x + SymBoardFromCenter, table.max.y, table.center.z);
        holder.localRotation = Quaternion.Euler(0f, -4f, 0f);
        Material wood = GameArt.Lit("EchiquierBois", new Color(0.3f, 0.19f, 0.1f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 5), 0.3f);
        var plate = GameArt.Prim(PrimitiveType.Cube, holder, new Vector3(0f, SymBoardThickness * 0.5f, 0f), new Vector3(SymBoardSize, SymBoardThickness, SymBoardSize), wood);
        plate.name = "Plateau";
        var image = Resources.Load<Texture2D>("Art/Decor/Echiquier_BaseColor");
        if (image != null)
        {
            var top = GameArt.Prim(PrimitiveType.Quad, holder, new Vector3(0f, SymBoardThickness + 0.001f, 0f), new Vector3(SymBoardSize, SymBoardSize, 1f),
                GameArt.Lit("Echiquier", Color.white, image, 0.25f));
            top.name = "Cases";
            top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        float square = (SymBoardSize - 2f * SymBoardBorder) / 8f, y = SymBoardThickness + 0.001f;
        var squares = new List<int>();
        for (int k = 0; k < 64; k++) squares.Add(k);
        Material white = GameArt.Lit("ChessWhite", new Color(0.9f, 0.9f, 0.88f), null, 0.85f), black = GameArt.Lit("ChessBlack", new Color(0.04f, 0.04f, 0.045f), null, 0.85f);
        foreach (var (model, height, isWhite) in SymChessPieces)
        {
            int pick = rnd.Next(squares.Count), sq = squares[pick];
            squares.RemoveAt(pick);
            var piece = GameArt.SpawnModel("Decor/" + model, holder, height);
            if (piece == null) continue;
            piece.name = "Echecs_" + model;
            foreach (var c in piece.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            float px = -SymBoardSize * 0.5f + SymBoardBorder + (sq % 8 + 0.5f) * square, pz = -SymBoardSize * 0.5f + SymBoardBorder + (sq / 8 + 0.5f) * square;
            piece.transform.localRotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
            piece.transform.localPosition = new Vector3(px, y, pz);
            // La base de la pièce posée sur sa case.
            Bounds pb = BoundsIn(holder, piece);
            piece.transform.localPosition += new Vector3(px - pb.center.x, y - pb.min.y, pz - pb.center.z);
            foreach (var r in piece.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int k = 0; k < mats.Length; k++) mats[k] = isWhite ? white : black;
                r.sharedMaterials = mats;
            }
        }
        return BoundsIn(office, plate);
    }

    // V0.8.9 (19, Note 05) : à côté de l'échiquier (à l'ouest), un vieux livre (celui des salles fermées des Blockhaus, 50 % plus
    // grand), posé à plat. Sur sa couverture, lisible depuis la chaise (au sud) : SCHACHNOVELLE (jamais traduit) et, dessous, la photo
    // de Stefan Zweig (une seule image, Resources/Art/Decor/CouvertureSchachnovelle : le titre tient dans la couverture).
    const float SymBookSize = 0.28f * 1.5f, SymBookGap = 0.08f, SymCoverInset = 0.86f;
    // Proportions de l'image de couverture (600 x 800 ; Unity la ramène à une puissance de deux).
    const float SymCoverAspect = 0.75f;

    static void SymBook(Transform office, Bounds table, Bounds board)
    {
        var pivot = new GameObject("LivreSchachnovelle").transform;
        pivot.SetParent(office, false);
        var book = GameArt.SpawnModelFloor("VieuxLivre", pivot, SymBookSize);
        if (book == null) return;
        foreach (var c in book.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        // Le dos du livre le long de x : sa longueur va vers le nord (le haut de la couverture).
        Bounds lb = BoundsIn(pivot, book);
        if (lb.size.x > lb.size.z) book.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * book.transform.localRotation;
        lb = BoundsIn(pivot, book);
        book.transform.localPosition -= new Vector3(lb.center.x, lb.min.y, lb.center.z);
        lb = BoundsIn(pivot, book);
        float x = board.size.x > 0f ? board.min.x - SymBookGap - lb.extents.x : table.center.x - 0.3f;
        pivot.localPosition = new Vector3(Mathf.Max(x, table.min.x + 0.45f + lb.extents.x), table.max.y + 0.001f, table.center.z - 0.05f);
        pivot.localRotation = Quaternion.Euler(0f, 9f, 0f);
        var cover = Resources.Load<Texture2D>("Art/Decor/CouvertureSchachnovelle");
        if (cover == null || cover.height <= 0) return;
        // Couverture : la plus grande image aux proportions de la texture qui tient dans le dessus du livre.
        float aspect = SymCoverAspect, w = lb.size.x * SymCoverInset, h = lb.size.z * SymCoverInset;
        if (w / h > aspect) w = h * aspect; else h = w / aspect;
        var mat = new Material(Shader.Find("Sprites/Default")) { name = "CouvertureSchachnovelle", mainTexture = cover };
        var quad = GameArt.Prim(PrimitiveType.Quad, pivot, new Vector3(lb.center.x, lb.max.y + 0.002f, lb.center.z), new Vector3(w, h, 1f), mat);
        quad.name = "Couverture";
        // À plat, face vers le haut, le haut du titre vers le nord.
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // V0.8.6 : recul de la photo depuis l'arrière du plateau de la commode.
    const float SymPhotoBack = 0.06f;
    // V0.8.7 (19, Note 01) : porte-photo d'Anastasia deux fois plus grand (+100 %).
    const float SymPhotoScale = 2f;
    const float SymTableLength = 2.1f, SymTableHeight = 0.78f, SymCommodeSize = 1.4f, SymBenchLength = 1.8f;
    // V0.8.5 : débris de verre dispersés au sol dans un cercle de 2,4 m de diamètre (son centre à 'SymGlassFromTable' du bout ouest de
    // la table), 2 morceaux posés sur la table.
    const float SymGlassDiameter = 2.4f, SymGlassFromTable = 0.5f, SymGlassLift = 0.012f;
    const int SymGlassOnTable = 2;
    // V0.8.5 : écart entre les morceaux posés sur la table et son bord ouest.
    const float SymGlassEdgeGap = 0.02f;
    // V0.8.5 (Note 01) : corbeille vide, 2 fois plus grosse (avant : 0,45 m).
    const float SymBinSize = 0.9f;
    const float SymWallGap = 0.12f + 0.01f;

    // V0.8.5 (18, Note 05) : la table centrale (taches de sang sur un bord), une chaise à côté (celle du Bureau L.I.V.), les morceaux
    // de verre d'une bouteille brisée près de la table ; contre les murs, 3 commodes (celles des Blockhaus), 2 établis et une vieille
    // corbeille ; des gouttes de sang de la table à l'ascenseur (comme au Vestiaire) ; au plafond, les poutres du Château (l'ampoule
    // reste). Décor fixe, le même chez tous.
    static void FurnishSym(Transform office, System.Action<Vector3, Vector3> box, float x0, float x1, float zs, float zn, float z, float cx,
        float h)
    {
        var rnd = new System.Random(1952);
        // Table centrale (à hauteur de table), sa longueur le long de la pièce.
        Bounds table = new Bounds(new Vector3(cx, 0.38f, z), new Vector3(SymTableLength, 0.76f, 1f));
        var tableGo = GameArt.SpawnModel("TableSYM", office, SymTableHeight);
        if (tableGo != null)
        {
            Bounds tb = GameArt.LocalBounds(tableGo.transform);
            if (tb.size.z > tb.size.x) tableGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            tableGo.transform.localPosition = new Vector3(cx, 0f, z);
            table = BoundsIn(office, tableGo);
            tableGo.transform.localPosition += new Vector3(cx - table.center.x, 0f, z - table.center.z);
            table = BoundsIn(office, tableGo);
            box(table.center, table.size);
        }
        else
        {
            Material wood = GameArt.Lit("BureauBois", new Color(0.32f, 0.2f, 0.11f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.3f);
            Deco(office, new Vector3(cx, 0.74f, z), new Vector3(SymTableLength, 0.05f, 1f), wood);
            box(table.center, table.size);
        }
        // Chaise à côté (côté sud), un peu tirée et de biais.
        var chair = BuildChair(office, new Vector3(cx - 0.45f, 0f, table.min.z - 0.38f), 12f);
        box(chair.localPosition + Vector3.up * 0.5f, new Vector3(0.5f, 1f, 0.5f));
        // V0.8.5 : les débris de la bouteille de verre verte (plus de bouteille entière), un peu transparents.
        ScatterGlass(office, table, new Vector3(table.min.x - SymGlassFromTable, 0f, z), chair.localPosition, rnd);
        // V0.8.9 (19, Notes 04 et 05) : un échiquier sur la table, quelques pièces dessus, et le livre SCHACHNOVELLE à côté (tirages à
        // part : le reste du Bureau ne bouge pas).
        Bounds board = SymChessboard(office, table, new System.Random(1881));
        SymBook(office, table, board);
        // Contre les murs : 0 sud (vers +Z), 1 nord (vers -Z), 2 ouest (vers +X) ; 'along' : position le long du mur.
        // Retourne l'encombrement du meuble posé (taille nulle sans le modèle).
        Bounds AgainstWall(string model, float size, int wall, float along)
        {
            var go = GameArt.SpawnModelFloor(model, office, size);
            if (go == null) return new Bounds(new Vector3(along, 0f, wall == 0 ? zs : zn), Vector3.zero);
            Vector3 inward = wall == 0 ? Vector3.forward : wall == 1 ? Vector3.back : Vector3.right;
            go.transform.localRotation = Quaternion.LookRotation(inward);
            Bounds b = BoundsIn(office, go);
            Vector3 shift = wall == 0 ? new Vector3(along - b.center.x, 0f, zs + SymWallGap - b.min.z)
                : wall == 1 ? new Vector3(along - b.center.x, 0f, zn - SymWallGap - b.max.z)
                : new Vector3(x0 + SymWallGap - b.min.x, 0f, along - b.center.z);
            go.transform.localPosition += shift + Vector3.up * -b.min.y;
            b = BoundsIn(office, go);
            box(b.center, b.size);
            return b;
        }
        // L'arrivée du toboggan (angle sud-ouest), l'ascenseur (nord, vers l'est) et la porte (est) restent dégagés (positions du
        // Bureau de 11 x 7,5 m, V0.8.5).
        AgainstWall("Etabli", SymBenchLength, 2, z + 1.9f);
        Bounds bench = AgainstWall("Etabli", SymBenchLength, 0, x0 + 4.3f);
        Bounds photoCommode = AgainstWall("Commode", SymCommodeSize, 0, x0 + 6.7f);
        // V0.8.7 (19, Note 02) : la Lettre LIV sur la commode nord, près du toboggan ; plus de commode sud-est (celle qui la portait).
        Bounds letterCommode = AgainstWall("Commode", SymCommodeSize, 1, x0 + 2.4f);
        // V0.8.6 (19, Note 02) : sur la commode sud, côté table, le porte-photo (celui du Bureau L.I.V.) et la photo d'Anastasia,
        // tournés vers la pièce ; trois bougies du Château tout près.
        if (photoCommode.size.y > 0.1f)
        {
            // V0.8.6 : la photo au fond du plateau (près du mur), une bougie de chaque côté.
            float top = photoCommode.max.y;
            Vector3 facing = new Vector3(0.25f, 0f, 1f).normalized;
            Transform frame = PhotoFrame(office, new Vector3(photoCommode.center.x, top, photoCommode.center.z), facing, TableauxArt.PhotoAnastasia);
            frame.localScale *= SymPhotoScale;
            Bounds fb = BoundsIn(office, frame.gameObject);
            frame.localPosition += new Vector3(0f, 0f, photoCommode.min.z + SymPhotoBack - fb.min.z);
            fb = BoundsIn(office, frame.gameObject);
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            float halfWidth = BoundsIn(frame, frame.gameObject).extents.x * frame.localScale.x;
            SymCandles(office, new Vector3(fb.center.x, top, fb.center.z), right, halfWidth, rnd);
            // V0.8.9 (19, Note 02) : la place de la Peluche Lapin (posée par l'hôte, GameSession.PlaceSymRabbit), au bout est du
            // plateau, devant, tournée vers la pièce.
            RabbitSpot = new GameObject("PlacePeluchelapin").transform;
            RabbitSpot.SetParent(office, false);
            RabbitSpot.localPosition = new Vector3(photoCommode.max.x - SymRabbitFromEnd, top, photoCommode.max.z - SymRabbitFromFront);
            RabbitSpot.localRotation = Quaternion.LookRotation(new Vector3(-0.6f, 0f, 1f));
        }
        else RabbitSpot = null;
        // V0.8.9 (19, Note 01) : Photo_SYM au mur sud, entre la commode de la photo et l'angle sud-est, à hauteur des yeux.
        Poster(office, TableauxArt.PhotoSym, new Vector3(x0 + SymPhotoWallX, EyeHeight, zs), Vector3.forward, SymPhotoWallHeight);
        // V0.8.6 (17.4, S7) : la Lettre LIV, à plat sur une commode (posée par l'hôte, GameSession.PlaceLettreLiv). V0.8.7 : la commode
        // nord, près du toboggan, lisible depuis la pièce.
        LetterSpot = new GameObject("PlaceLettreLIV").transform;
        LetterSpot.SetParent(office, false);
        LetterSpot.localPosition = letterCommode.size.y > 0.1f ? new Vector3(letterCommode.center.x, letterCommode.max.y, letterCommode.center.z)
            : new Vector3(x0 + 2.4f, 0f, zn - 1f);
        LetterSpot.localRotation = Quaternion.Euler(0f, 20f, 0f);
        // V0.8.6 (19, Note 03) : sur l'établi sud, un robot inanimé adossé au mur (plus de post-it au-dessus).
        if (bench.size.y > 0.1f)
        {
            RobotOnBench(office, bench, zs, box);
            // Le robot est à 0,25 m à l'ouest du milieu de l'établi ; vu de la pièce (regard vers le sud), sa gauche est à l'est (+X).
            WipNote(office, new Vector3(bench.center.x - 0.25f + SymWipFromRobot, bench.max.y + SymWipAboveBench, zs + 0.012f));
            WrenchSpot = new GameObject("PlaceClefMolette").transform;
            WrenchSpot.SetParent(office, false);
            WrenchSpot.localPosition = new Vector3(bench.max.x - SymWrenchFromEnd, bench.max.y, bench.center.z + 0.05f);
            WrenchSpot.localRotation = Quaternion.Euler(0f, SymWrenchYaw, 0f);
        }
        else WrenchSpot = null;
        AgainstWall("Corbeille", SymBinSize, 1, x0 + 4.2f);
        // Gouttes de sang : du centre du sol de l'ascenseur (V0.8.5, Note 04 ; avant : de son entrée) jusqu'au bord taché de la table
        // (sa flaque au bout).
        BloodPath(office, LiftFloorCenter(SymLiftX, zn), new Vector3(table.max.x - 0.3f, 0f, table.max.z + 0.15f), rnd, LiftDoorway(SymLiftX, zn));
        // Poutres du Château, d'un mur long à l'autre (le petit côté), espacées comme au Château ; l'ampoule tombe entre deux. V0.8.6 :
        // plus de trou au plafond, des poutres aussi au-dessus de l'arrivée.
        var beams = new MeshBuilder();
        float bw = WorldBuilder.ChateauBeamWidth, bh = WorldBuilder.ChateauBeamHeight, step = WorldBuilder.ChateauBeamSpacing;
        float y = h - bh * 0.5f - 0.01f;
        int faces = 63 & ~(1 << 2);
        for (float bx = cx + step * 0.5f; bx < x1 - 0.4f; bx += step) BeamAt(bx);
        for (float bx = cx - step * 0.5f; bx > x0 + 0.4f; bx -= step) BeamAt(bx);
        void BeamAt(float bx)
        {
            beams.Box(new Vector3(bx, y, (zs + zn) * 0.5f), new Vector3(bw, bh, zn - zs), 0.6f, faces);
        }
        if (!beams.IsEmpty) GameArt.MeshObject("Poutres", office, beams.Build("PoutresSYM"), WorldBuilder.ChateauBeamMaterial);
    }
}

// V0.8.2 (17.3) : boîtier de la cabine d'un ascenseur (Vestiaire, Bureau SYM). Objet interactif : ascenseur désactivé, un clic ne fait
// qu'un son (Ascenseur_OFF, entendu par tous) ; activé (barre de fer retirée du boîtier du Bureau SYM), il téléporte le joueur dans
// la cabine de l'autre ascenseur, avec un fondu au noir.
public class LiftBox : Interactable
{
    public const int Vestiaire = 1, Sym = 2;
    static readonly Dictionary<int, LiftBox> all = new Dictionary<int, LiftBox>();

    public int Id { get; private set; }
    Transform arrival;
    // Profondeur du boîtier (de son dos, contre la paroi, à sa face).
    public float Depth { get; private set; } = 0.2f;

    public static LiftBox Get(int id) => all.TryGetValue(id, out var b) && b != null ? b : null;

    public Vector3 ArrivalPosition => arrival.position;
    public float ArrivalYaw => arrival.eulerAngles.y;
    public Vector3 SoundPoint => transform.position + transform.forward * Depth;

    // 'model' : le boîtier posé contre la paroi (null sans le modèle : une simple boîte grise) ; 'arrivalLocal' : où arrive un joueur
    // téléporté dans cette cabine (hauteur du personnage), tourné vers la sortie (-Z), dans le repère de 'lift'.
    public static LiftBox Create(GameObject model, Transform lift, Vector3 wallPoint, Vector3 inward, int id, Vector3 arrivalLocal)
    {
        if (model == null)
        {
            model = new GameObject("BoitierAscenseur");
            model.transform.SetParent(lift, false);
            model.transform.localPosition = wallPoint;
            model.transform.localRotation = Quaternion.LookRotation(inward);
            var body = GameArt.Prim(PrimitiveType.Cube, model.transform, new Vector3(0f, 0f, 0.1f), new Vector3(0.35f, 0.5f, 0.2f),
                GameArt.Lit("BoitierGris", new Color(0.35f, 0.36f, 0.34f), null, 0.4f));
            Object.Destroy(body.GetComponent<Collider>());
        }
        var box = model.AddComponent<LiftBox>();
        box.Id = id;
        Bounds b = GameArt.LocalBounds(model.transform);
        box.Depth = Mathf.Max(0.05f, b.max.z);
        box.FitTrigger(new Vector3(0.3f, 0.4f, 0.15f));
        box.arrival = new GameObject("ArriveeAscenseur").transform;
        box.arrival.SetParent(lift, false);
        box.arrival.localPosition = arrivalLocal;
        box.arrival.localRotation = Quaternion.LookRotation(Vector3.back);
        all[id] = box;
        return box;
    }

    // Note 10 (18) : aucun texte d'information.
    public override string Prompt => "";
    public override void Interact() => GameSession.Instance.UseLiftBox(Id);

    void OnDestroy()
    {
        if (all.TryGetValue(Id, out var b) && b == this) all.Remove(Id);
    }
}

// V0.8.2 (17.3) : barre de fer qui transperce le boîtier de l'ascenseur du Bureau SYM, d'où sort une fumée (celle des rouages de La
// Tour). Objet interactif : la retirer (état tenu par l'hôte, GameSession.SymLiftActive) la fait tomber au sol (Boulon grave, puis
// Chaine_Brise grave au sol) ; la fumée s'en va peu à peu.
public class IronBar : Interactable
{
    public static IronBar Current { get; private set; }
    const float Length = 0.95f, Radius = 0.022f, Tilt = 24f;
    const float SlideTime = 0.18f, SlideOut = 0.25f, Gravity = 9.81f, SmokeRate = 40f, SmokeFade = 4f;

    LiftBox box;
    Transform bar;
    ParticleSystem smoke;
    Vector3 smokePoint;
    float smokeLevel = 1f, smokeDebt;
    bool pulled;
    // Chute : temps écoulé (-1 : aucune), départ, glissement hors du boîtier, vitesse, arrivée au sol.
    float fallTime = -1f;
    Vector3 homePos, slideTo, fallVelocity, restPos;
    Quaternion homeRot, restRot;
    float floorY;

    public static IronBar Create(LiftBox liftBox)
    {
        var go = new GameObject("BarreDeFer");
        Transform holder = liftBox.transform;
        go.transform.SetParent(holder.parent, false);
        var bar = go.AddComponent<IronBar>();
        bar.box = liftBox;
        bar.bar = go.transform;
        // Dans le repère du boîtier (+Z : vers la cabine) : en travers, un peu inclinée, devant le milieu de sa profondeur.
        Vector3 center = holder.TransformPoint(new Vector3(0f, 0.02f, liftBox.Depth * 0.55f));
        Quaternion rot = holder.rotation * Quaternion.Euler(0f, 0f, 90f + Tilt);
        go.transform.SetPositionAndRotation(center, rot);
        Material iron = GameArt.Lit("BarreDeFer", new Color(0.2f, 0.17f, 0.15f), GameArt.Noise("rust", 64, 0.7f, 0.35f, 5), 0.35f);
        var rod = GameArt.Prim(PrimitiveType.Cylinder, go.transform, Vector3.zero, new Vector3(Radius * 2f, Length * 0.5f, Radius * 2f), iron);
        Object.Destroy(rod.GetComponent<Collider>());
        rod.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(0.12f, Length, 0.12f);
        bar.homePos = go.transform.localPosition;
        bar.homeRot = go.transform.localRotation;
        // Au sol de la cabine, couchée devant le boîtier.
        bar.floorY = holder.parent.position.y;
        Vector3 rest = holder.position + holder.forward * 0.5f;
        rest.y = bar.floorY + Radius;
        bar.restPos = holder.parent.InverseTransformPoint(rest);
        bar.restRot = Quaternion.Inverse(holder.parent.rotation) * Quaternion.LookRotation(Quaternion.Euler(0f, 18f, 0f) * holder.right, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
        // Fumée qui sort du boîtier, autour de la barre.
        bar.smokePoint = new Vector3(0f, 0.12f, liftBox.Depth * 0.7f);
        bar.smoke = Fx.GearSmoke(holder, bar.smokePoint, 0.3f);
        Current = bar;
        bar.SetPulled(GameSession.SymLiftActive, false);
        return bar;
    }

    public override bool CanInteract => !pulled;
    // Note 10 (18) : aucun texte d'information.
    public override string Prompt => "";
    public override void Interact() => GameSession.Instance.PullIronBar();

    public void SetPulled(bool value, bool animate)
    {
        if (value && !pulled && animate)
        {
            GameAudio.Play3D("boulon", transform.position, 1f, 20f, 0f, 0.6f);
            fallTime = 0f;
            slideTo = homePos + Quaternion.Inverse(transform.parent.rotation) * (box.transform.forward * SlideOut);
            fallVelocity = box.transform.forward * 0.6f;
        }
        pulled = value;
        if (!value)
        {
            fallTime = -1f;
            transform.localPosition = homePos;
            transform.localRotation = homeRot;
            smokeLevel = 1f;
        }
        else if (!animate)
        {
            fallTime = -1f;
            transform.localPosition = restPos;
            transform.localRotation = restRot;
            smokeLevel = 0f;
        }
        UpdateOutline();
    }

    void Update()
    {
        // La fumée s'en va progressivement une fois la barre retirée.
        if (pulled) smokeLevel = Mathf.MoveTowards(smokeLevel, 0f, Time.deltaTime / SmokeFade);
        if (smoke != null && smokeLevel > 0f)
        {
            smokeDebt += SmokeRate * smokeLevel * Time.deltaTime;
            int n = Mathf.Min(8, (int)smokeDebt);
            smokeDebt -= n;
            if (n > 0) Fx.EmitSmoke(smoke, box.transform.TransformPoint(smokePoint), 0.08f, n);
        }
        if (fallTime < 0f) return;
        fallTime += Time.deltaTime;
        if (fallTime < SlideTime)
        {
            // Elle sort du boîtier...
            transform.localPosition = Vector3.Lerp(homePos, slideTo, fallTime / SlideTime);
            return;
        }
        // ... puis tombe et se couche au sol.
        fallVelocity += Vector3.down * Gravity * Time.deltaTime;
        Vector3 p = transform.position + fallVelocity * Time.deltaTime;
        Quaternion goal = transform.parent.rotation * restRot;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 260f * Time.deltaTime);
        if (p.y <= floorY + Radius)
        {
            p.y = floorY + Radius;
            transform.position = p;
            transform.rotation = goal;
            fallTime = -1f;
            GameAudio.Play3D("roi_chain_break", p, 0.9f, 20f, 0f, 0.45f);
            return;
        }
        transform.position = p;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
