using UnityEngine;

// V0.8 (17.3) : le tunnel caché (tunnel d'élevage canin) entre la Salle du Tableau et le Hub 0, et le tableau qui le cache.
// Le tunnel reprend celui du Hub 1 : tube de béton sombre de 3 m de diamètre, sol plat surélevé de 0,95 m (on y entre d'un saut),
// poussière qui tombe, caméra à la première personne. Construit dans le repère du Hub 0 (son centre à l'origine, son sud vers -Z,
// tourné vers la salle) : il part de la bouche percée dans le mur du chapiteau et traverse le mur du bord de zone.
public static partial class ControlWing
{
    public static float HiddenTunnelTop => TunnelTop;

    // 'length' : du mur du chapiteau (face extérieure) au mur du bord de zone (face extérieure) ; 'zoneWall' : épaisseur de ce mur.
    public static void BuildHiddenTunnel(Transform hub, float length, float zoneWall)
    {
        var root = new GameObject("TunnelCache").transform;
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
        Material concrete = GameArt.Lit("TunnelBeton", new Color(0.075f, 0.075f, 0.08f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.08f);
        Material black = GameArt.Lit("ControlNoir", new Color(0.018f, 0.018f, 0.02f), null, 0.25f);

        // Bouche dans le mur du chapiteau (pan percé d'un trou rond, toile rouge côté Hub), comme au Hub 1.
        float halfSeg = (2f * Mathf.PI * (WallInner + 0.15f) / 32f + 0.08f) * 0.5f;
        System.Func<float, float, bool> mouthHole = (x, y) => x * x + (y - TunnelAxis) * (y - TunnelAxis) < TunnelRadius * TunnelRadius && y > 0f;
        var mouth = new Mesh2();
        mouth.UvOf = p => new Vector2((halfSeg - p.x) / (halfSeg * 2f), (p.y + Elevation) / HubWallHeight);
        mouth.PlateWithHole(new Vector3(0f, 0f, -WallInner), Vector3.right, Vector3.up, -halfSeg, halfSeg, -Elevation, HubWallHeight - Elevation, mouthHole, 0.025f, 0f);
        GameArt.MeshObject("BoucheTunnel", root, mouth.Build("BoucheTunnel"), GameArt.Lit("HubRed", new Color(0.72f, 0.08f, 0.1f), GameArt.Canvas(), 0.85f));
        Box(new Vector3(0f, (TunnelTop + HubWallHeight - Elevation) * 0.5f, -WallInner - 0.15f), new Vector3(halfSeg * 2f, HubWallHeight - Elevation - TunnelTop, 0.3f));
        Box(new Vector3(0f, -Elevation * 0.5f, -WallInner - 0.15f), new Vector3(halfSeg * 2f, Elevation, 0.3f));

        // Tube jusqu'à la face du mur du bord de zone côté salle (le tableau le cache).
        float z0 = -WallInner - 0.02f, zWallOut = -(WallOuter + length), z1 = zWallOut - zoneWall + 0.01f;
        if (!BuildSegments(root, z0, z1))
        {
            var tube = new Mesh2();
            tube.Tube(TunnelAxis, TunnelRadius, z0, z1, 32);
            GameArt.MeshObject("Tunnel", root, tube.Build("Tunnel"), concrete);
        }
        BuildDust(root, z0, z1);
        Material junction = tunnelMat != null ? tunnelMat : concrete;
        var back = new Mesh2();
        back.PlateWithHole(new Vector3(0f, 0f, -WallInner - 0.3f), Vector3.right, Vector3.up, -halfSeg, halfSeg, -Elevation, HubWallHeight - Elevation, mouthHole, 0.025f, 0f);
        GameArt.MeshObject("BoucheTunnelArriere", root, back.Build("BoucheTunnelArriere"), junction);
        var rim = new Mesh2();
        rim.Tube(TunnelAxis, TunnelRadius - 0.01f, -WallInner - 0.005f, -WallInner - 0.31f, 48);
        GameArt.MeshObject("JonctionTunnel", root, rim.Build("JonctionTunnel"), junction);
        float neighbourEdge = WallInner * Mathf.Sin(Mathf.PI / 16f) - halfSeg * Mathf.Cos(Mathf.PI / 16f) - 0.008f;
        foreach (float sx in new[] { -1f, 1f })
        {
            float x = sx * neighbourEdge, za = -WallInner + 0.004f, zb = -WallInner - 0.33f;
            var cheek = new Mesh2();
            cheek.Quad(new Vector3(x, -0.05f, za), new Vector3(x, -0.05f, zb), new Vector3(x, TunnelTop + 0.05f, zb), new Vector3(x, TunnelTop + 0.05f, za), 0.5f);
            GameArt.MeshObject(sx < 0f ? "JonctionGauche" : "JonctionDroite", root, cheek.Build("JonctionCote"), junction);
        }
        // Le trou du mur du bord de zone est rectangulaire (3 m x 2,5 m) : ses coins, hors du tube, sont bouchés sur les deux faces
        // du mur.
        foreach (float z in new[] { zWallOut - 0.005f, zWallOut - zoneWall + 0.005f })
        {
            var collar = new Mesh2();
            collar.PlateWithHole(new Vector3(0f, 0f, z), Vector3.right, Vector3.up, -TunnelRadius - 0.05f, TunnelRadius + 0.05f, -0.05f, TunnelTop + 0.05f, mouthHole, 0.025f, 0f);
            GameArt.MeshObject("CollierMur", root, collar.Build("CollierMur"), junction);
        }

        var floor = new Mesh2();
        floor.Quad(new Vector3(-FloorHalf, 0.005f, z0), new Vector3(FloorHalf, 0.005f, z0), new Vector3(FloorHalf, 0.005f, z1), new Vector3(-FloorHalf, 0.005f, z1), 0.5f);
        var floorGo = GameArt.MeshObject("SolTunnel", root, floor.Build("SolTunnel"), black);
        floorGo.layer = TunnelFloorLayer;
        floorGo.GetComponent<Renderer>().reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        float len = z0 - z1, mid = (z0 + z1) * 0.5f;
        // Massif du sol (côté salle, sa face est le rebord sur lequel on saute), plafond et côtés du tube.
        Box(new Vector3(0f, -(Elevation + 1f) * 0.5f, mid), new Vector3(FloorHalf * 2f + 1f, Elevation + 1f, len));
        Box(new Vector3(0f, TunnelTop + 0.15f, mid), new Vector3(FloorHalf * 2f + 1f, 0.3f, len));
        foreach (float s in new[] { -1f, 1f })
            Box(new Vector3(s * (FloorHalf + 0.15f), TunnelTop * 0.5f, mid), new Vector3(0.3f, TunnelTop, len));
        TunnelZones.Register(root, root.TransformPoint(new Vector3(0f, TunnelAxis, z0)), root.TransformPoint(new Vector3(0f, TunnelAxis, z1)), TunnelRadius + 0.2f);
    }

    // Le tableau de la Salle du Tableau (Tableau_Fille dans un cadre du Château), accroché droit au mur, centré sur 'center' (sur la
    // face du mur), tourné vers 'inward'. Assez grand pour cacher toute l'ouverture du tunnel, entre 'minY' et 'maxY'. Aucune collision.
    public static void HangGirlPainting(Transform parent, Vector3 center, Vector3 inward, float minY, float maxY)
    {
        Texture2D image = TableauxArt.TableauFille;
        float aspect = image != null ? ImageAspects.Of(image) : 0.75f;
        // Le cadre couvre l'ouverture (largeur 2 x 1,5 m, hauteur 2,5 m) avec une marge, sans sortir de [minY, maxY].
        float need = Mathf.Max((TunnelRadius * 2f + 0.5f) / aspect, TunnelTop + 0.6f);
        float half = Mathf.Min(need * 0.5f, center.y - minY, maxY - center.y);
        var pivot = Portrait(parent, center, inward, image, "TableauFille", 0f, half * 2f, 0.78f);
        pivot.name = "TableauFille";
        foreach (var r in pivot.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
