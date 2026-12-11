using System.IO;
using UnityEditor;
using UnityEngine;

// Icônes d'inventaire (Resources/Icons/<ItemType>.png, importées en sprites) :
// photographie des modèles Meshy sur fond transparent. Les icônes sans modèle (Post-It, Clé) sont des images
// générées, déposées telles quelles dans le dossier ; ce menu ne fait que (ré)importer leurs réglages.
public static class IconRenderer
{
    const string IconDir = "Assets/Resources/Icons";
    const int Size = 256;

    [MenuItem("FunGame/Générer les icônes d'inventaire")]
    public static void Generate()
    {
        if (!AssetDatabase.IsValidFolder(IconDir)) AssetDatabase.CreateFolder("Assets/Resources", "Icons");
        // Certains modèles Meshy ont un socle : on cadre la partie haute (l'objet lui-même).
        // V0.5.1 : la Cuisse de poulet remplace la Croquette (objet 1).
        Render("DuckSolo", ItemType.Canard, new Vector3(8f, -140f, 0f), 0f);
        Render("Balise", ItemType.Balise, new Vector3(10f, -150f, 0f), 0f);
        Render("Teleporteur", ItemType.Teleporteur, new Vector3(45f, -150f, 0f), 0f);
        // V0.4.6 : l'Os (monticules) et le Canon (Terminal).
        Render("Os", ItemType.Os, new Vector3(25f, -20f, 0f), 0f);
        Render("CanonSolo", ItemType.Canon, new Vector3(20f, -130f, 0f), 0f);
        // V0.4.7 : objets uniques.
        Render("Television", ItemType.Television, new Vector3(10f, -160f, 0f), 0f);
        Render("Trampoline", ItemType.Trampoline, new Vector3(30f, -150f, 0f), 0f);
        Render("ClocheDecorative", ItemType.ClocheDecorative, new Vector3(10f, -150f, 0f), 0f);
        // Peluches et Boule de Disco arc-en-ciel (V0.7.2 : Super Monticules).
        Render("PelucheLapin", ItemType.PelucheLapin, new Vector3(5f, -160f, 0f), 0f);
        Render("PeluchePingouin", ItemType.PeluchePingouin, new Vector3(5f, -160f, 0f), 0f);
        Render("PelucheSinge", ItemType.PelucheSinge, new Vector3(5f, -160f, 0f), 0f);
        Render("PelucheChat", ItemType.PelucheChat, new Vector3(5f, -160f, 0f), 0f);
        Render("BouleDisco", ItemType.BouleDisco, new Vector3(10f, -150f, 0f), 0f);
        AssetDatabase.Refresh();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconDir }))
            ConfigureSprite(AssetDatabase.GUIDToAssetPath(guid));
        Debug.Log("Icônes d'inventaire générées.");
    }

    // V0.7.11 (Note 11) : icônes des nouveaux objets (Mégaphone, Métronome, Super Balle, Collier à Laisse, Lunettes PEACE, Sac à Os,
    // Journal) ; la Notice reprend l'icône du Protocole (même plaque).
    [MenuItem("FunGame/Générer les icônes V0.7.11")]
    public static void RenderV0711()
    {
        Render("Megaphone", ItemType.Megaphone, new Vector3(10f, -120f, 0f), 0f);
        Render("Metronome", ItemType.Metronome, new Vector3(10f, -160f, 0f), 0f);
        Render("SuperBalle", ItemType.SuperBalle, new Vector3(15f, -150f, 0f), 0f, round: true);
        Render("Collier", ItemType.Collier, new Vector3(40f, -150f, 0f), 0f);
        Render("Lunettes", ItemType.Lunettes, new Vector3(10f, 180f, 0f), 0f);
        Render("SacOs", ItemType.SacOs, new Vector3(10f, 180f, 0f), 0f);
        Render("Journal", ItemType.Journal1, new Vector3(60f, 180f, 0f), 0f);
        AssetDatabase.Refresh();
        if (File.Exists(IconDir + "/Journal1.png")) { AssetDatabase.DeleteAsset(IconDir + "/Journal.png"); AssetDatabase.MoveAsset(IconDir + "/Journal1.png", IconDir + "/Journal.png"); }
        if (!File.Exists(IconDir + "/Notice.png")) AssetDatabase.CopyAsset(IconDir + "/Protocole.png", IconDir + "/Notice.png");
        AssetDatabase.Refresh();
        foreach (string name in new[] { "Megaphone", "Metronome", "SuperBalle", "Collier", "Lunettes", "SacOs", "Journal", "Notice" })
            ConfigureSprite(IconDir + "/" + name + ".png");
    }

    // V0.7.10 : seule l'icône de la Balise (nouveau modèle : pion d'échecs blanc).
    [MenuItem("FunGame/Générer l'icône de la Balise")]
    public static void RenderBeacon()
    {
        Render("Balise", ItemType.Balise, new Vector3(10f, -150f, 0f), 0f);
        AssetDatabase.Refresh();
        ConfigureSprite(IconDir + "/" + ItemType.Balise + ".png");
    }

    // V0.7.24 (17.4, S3) : icône de la Cassette (modèle Meshy, vue de face).
    [MenuItem("FunGame/Générer l'icône de la Cassette")]
    public static void RenderCassette()
    {
        Render("Cassette", ItemType.Cassette, CassetteView, 0f);
        AssetDatabase.Refresh();
        ConfigureSprite(IconDir + "/" + ItemType.Cassette + ".png");
    }

    // V0.7.31 : icône de la Clef à Molette ; la Notice 2 reprend celle de la Notice.
    [MenuItem("FunGame/Générer les icônes V0.7.31")]
    public static void RenderV731()
    {
        Render("ClefMolette", ItemType.ClefMolette, new Vector3(0f, 180f, 45f), 0f);
        string notice = IconDir + "/" + ItemType.Notice2 + ".png";
        if (!System.IO.File.Exists(notice)) AssetDatabase.CopyAsset(IconDir + "/" + ItemType.Notice + ".png", notice);
        AssetDatabase.Refresh();
        ConfigureSprite(IconDir + "/" + ItemType.ClefMolette + ".png");
        ConfigureSprite(notice);
    }

    // V0.8.4 (Note 03) : la Notice 3 reprend l'icône de la Notice (plus de Notice 4, Note 01). V0.8.5 (Note 01) : plus de Statuette.
    [MenuItem("FunGame/Générer les icônes V0.8.4")]
    public static void RenderV084()
    {
        foreach (var type in new[] { ItemType.Notice3 })
        {
            string path = IconDir + "/" + type + ".png";
            if (!File.Exists(path)) AssetDatabase.CopyAsset(IconDir + "/" + ItemType.Notice + ".png", path);
        }
        AssetDatabase.Refresh();
        foreach (var type in new[] { ItemType.Notice3 })
            ConfigureSprite(IconDir + "/" + type + ".png");
    }

    public static Vector3 CassetteView = new Vector3(15f, -160f, 0f);

    // V0.7.27 (17.4, S4) : la Liste des Sujets reprend l'icône du Protocole (même plaque).
    [MenuItem("FunGame/Générer l'icône de la Liste des Sujets")]
    public static void RenderSubjectList()
    {
        string path = IconDir + "/" + ItemType.ListeSujets + ".png";
        if (!File.Exists(path)) AssetDatabase.CopyAsset(IconDir + "/Protocole.png", path);
        AssetDatabase.Refresh();
        ConfigureSprite(path);
    }

    // V0.7.14 : icône de la Super Balle, bien ronde (comme en jeu).
    [MenuItem("FunGame/Générer l'icône de la Super Balle")]
    public static void RenderSuperBall()
    {
        Render("SuperBalle", ItemType.SuperBalle, new Vector3(15f, -150f, 0f), 0f, round: true);
        AssetDatabase.Refresh();
        ConfigureSprite(IconDir + "/" + ItemType.SuperBalle + ".png");
    }

    // 'round' : le modèle est ramené à la même dimension dans les trois directions (Super Balle sphérique, V0.7.13 Note 05).
    static void Render(string model, ItemType type, Vector3 viewAngles, float skipBottom, string material = null, Color tint = default, bool round = false)
    {
        var prefab = Resources.Load<GameObject>("Art/" + model);
        if (prefab == null)
        {
            Debug.LogWarning("Icône : modèle " + model + " introuvable.");
            return;
        }
        // Scène isolée, loin du reste.
        var root = new GameObject("IconStudio");
        root.transform.position = new Vector3(0f, -500f, 0f);
        var pivot = new GameObject("Pivot").transform;
        pivot.SetParent(root.transform, false);
        var go = Object.Instantiate(prefab, pivot);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = prefab.transform.localRotation; // rotation d'import conservée (FBX Meshy remaillés)
        if (round)
        {
            Bounds raw = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { raw = r.bounds; first = false; } else raw.Encapsulate(r.bounds); }
            float s = Mathf.Max(raw.size.x, Mathf.Max(raw.size.y, raw.size.z));
            if (raw.size.x > 1e-4f && raw.size.y > 1e-4f && raw.size.z > 1e-4f)
                pivot.localScale = new Vector3(s / raw.size.x, s / raw.size.y, s / raw.size.z);
        }
        // Variante d'un modèle : même maillage, autre matériau.
        var swap = material != null ? Resources.Load<Material>("Art/" + material) : null;
        if (swap != null)
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = swap;
        // Variante teintée (tickets, boules à facettes) : copie du matériau, sans toucher à l'asset.
        if (tint.a > 0f)
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = new Material(r.sharedMaterial) { color = tint };

        Bounds all = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) all.Encapsulate(r.bounds);
        // Cadrage sur les sommets au-dessus du socle ('skipBottom' : part de la hauteur ignorée).
        float minY = all.min.y + all.size.y * skipBottom;
        Bounds b = new Bounds();
        bool any = false;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            foreach (var v in mf.sharedMesh.vertices)
            {
                Vector3 w = mf.transform.TransformPoint(v);
                if (w.y < minY) continue;
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                else b.Encapsulate(w);
            }
        if (!any) b = all;

        var light = new GameObject("Key").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.transform.SetParent(root.transform, false);
        fill.type = LightType.Directional;
        fill.intensity = 0.5f;
        fill.transform.rotation = Quaternion.Euler(10f, 150f, 0f);

        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.transform.SetParent(root.transform, false);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.orthographic = true;
        cam.orthographicSize = b.extents.magnitude * 1.02f;
        Quaternion rot = Quaternion.Euler(viewAngles);
        cam.transform.SetPositionAndRotation(b.center - rot * Vector3.forward * (b.extents.magnitude * 4f), rot);
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = b.extents.magnitude * 8f;

        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        cam.targetTexture = rt;
        var oldAmbient = RenderSettings.ambientLight;
        var oldFog = RenderSettings.fog;
        RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.45f);
        RenderSettings.fog = false;
        cam.Render();
        RenderSettings.ambientLight = oldAmbient;
        RenderSettings.fog = oldFog;

        RenderTexture.active = rt;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(IconDir, type + ".png"), tex.EncodeToPNG());

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(root);
    }

    static void ConfigureSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 256;
        importer.SaveAndReimport();
    }
}
