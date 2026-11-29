using System.Collections.Generic;
using UnityEngine;

// V0.7.25 (chapitre 17.3, Notes 05 et 06) :
// - Control Room : deux groupes de 4 tuyaux d'épaisseurs différentes, du sol au plafond (schéma de la Note 05).
// - Vestiaire (3,5 m de haut, 5 m de large, 12 m de long) : sol de la couleur de celui de la Control Room, plinthes grises (comme
//   celles des Blockhaus), taches grises et noires sur les murs, tuyaux au plafond d'un bout à l'autre, vieux bancs en bois (Meshy) du
//   côté des casiers et de l'Ascenseur, penderies et cintres (Meshy) où pendent les costumes vides des 8 skins (CostumeArt).
public static partial class ControlWing
{
    // ---------- Control Room : tuyaux du sol au plafond ----------

    // Schéma de la Note 05 (vu depuis le Hub, le tableau de bord en haut) : le haut du schéma est le mur sud, sa gauche l'est (+X).
    // Positions des deux groupes (fractions du schéma, de gauche à droite et de haut en bas).
    static readonly Vector2[] PipeClusters = { new Vector2(0.29f, 0.74f), new Vector2(0.73f, 0.49f) };

    static void ControlRoomPipes(Transform root, float hw, float south, float length, float h, System.Action<Vector3, Vector3> box)
    {
        ControlDecor.BeginPipes(root);
        var rnd = new System.Random(725);
        foreach (var at in PipeClusters)
        {
            Vector3 c = new Vector3(hw - at.x * hw * 2f, 0f, south + at.y * length);
            // Un gros tuyau et trois plus fins serrés autour de lui (rayons différents).
            float[] radii = { 0.2f, 0.13f, 0.1f, 0.07f };
            float start = (float)rnd.NextDouble() * 360f;
            for (int k = 0; k < radii.Length; k++)
            {
                Vector3 p = c;
                if (k > 0)
                {
                    float a = start + k * 115f;
                    p += Quaternion.Euler(0f, a, 0f) * Vector3.forward * (radii[0] + radii[k] + 0.03f);
                }
                ControlDecor.Pipe(radii[k], k % 2 == 0, new Vector3(p.x, -0.05f, p.z), new Vector3(p.x, h + 0.05f, p.z));
            }
            box(c + Vector3.up * (h * 0.5f), new Vector3(0.75f, h, 0.75f));
        }
        ControlDecor.EndPipes();
    }

    // ---------- Vestiaire ----------

    static void DressVestiaire(Transform wing, float x0, float x1, float z, float hw, float h, float zLiftA, float zLiftB, System.Action<Vector3, Vector3> box)
    {
        float zn = z + hw, zs = z - hw;
        // Plinthes grises au pied des murs (pas sous les portes ni l'Ascenseur).
        Material plinth = GameArt.Lit("PlintheVestiaire", new Color(0.42f, 0.42f, 0.41f), GameArt.Noise("concrete", 128, 0.8f, 0.2f, 17), 0.08f);
        const float ph = 0.3f, pr = 0.12f;
        void RunX(float a, float b, float wz, float inward)
        {
            if (b - a > 0.05f) Deco(wing, new Vector3((a + b) * 0.5f, ph * 0.5f, wz + inward * pr * 0.5f), new Vector3(b - a, ph, pr), plinth);
        }
        void RunZ(float a, float b, float wx, float inward)
        {
            if (b - a > 0.05f) Deco(wing, new Vector3(wx + inward * pr * 0.5f, ph * 0.5f, (a + b) * 0.5f), new Vector3(pr, ph, b - a), plinth);
        }
        RunX(x0, x1, zs, 1f);
        RunX(x0, zLiftA, zn, -1f);
        RunX(zLiftB, x1, zn, -1f);
        RunZ(zs + pr, z - DoorWidth * 0.5f, x0, 1f);
        RunZ(z + DoorWidth * 0.5f, zn - pr, x0, 1f);
        RunZ(zs + pr, z - OfficeDoorWidth * 0.5f, x1, -1f);
        RunZ(z + OfficeDoorWidth * 0.5f, zn - pr, x1, -1f);

        // Tuyaux au plafond, d'un bout à l'autre de la salle.
        ControlDecor.BeginPipes(wing);
        foreach (var (pz, r, dark) in new[] { (zn - 0.45f, 0.1f, true), (zn - 0.8f, 0.065f, false), (zs + 0.55f, 0.13f, true) })
        {
            float y = h - 0.12f - r;
            ControlDecor.Pipe(r, dark, new Vector3(x0 + 0.02f, y, pz), new Vector3(x1 - 0.02f, y, pz));
        }
        ControlDecor.EndPipes();

        Stains(wing, x0, x1, z, hw, h, zLiftA, zLiftB);

        // Vieux bancs en bois contre le mur, entre les casiers et l'Ascenseur. V0.7.26 (Note 09) : plus de banc devant les casiers ;
        // deux bancs côte à côte (avant : un seul).
        float mid = (x0 + 3.9f + zLiftA) * 0.5f;
        foreach (float s in new[] { -1f, 1f }) Bench(wing, new Vector3(mid + s * BenchSpacing * 0.5f, 0f, zn - 0.5f), 180f, box);
    }

    const float BenchSpacing = 2f;

    static void Bench(Transform parent, Vector3 at, float yaw, System.Action<Vector3, Vector3> box)
    {
        var go = GameArt.SpawnModelFloor("BancVestiaire", parent, 1.7f);
        if (go == null) return;
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Bounds b = GameArt.LocalBounds(go.transform);
        Vector3 size = Quaternion.Euler(0f, yaw, 0f) * b.size;
        box(at + Quaternion.Euler(0f, yaw, 0f) * b.center, new Vector3(Mathf.Abs(size.x), b.size.y, Mathf.Abs(size.z)));
    }

    // Taches grises et noires sur les murs (décalques, comme les traces de sang), loin des portes et des casiers.
    static void Stains(Transform parent, float x0, float x1, float z, float hw, float h, float liftA, float liftB)
    {
        var rnd = new System.Random(1985);
        float zn = z + hw, zs = z - hw;
        var atlas = StainAtlas();
        Material grey = new Material(Shader.Find("Sprites/Default")) { name = "TachesGrises", mainTexture = atlas, color = new Color(0.32f, 0.31f, 0.29f, 0.85f) };
        Material black = new Material(Shader.Find("Sprites/Default")) { name = "TachesNoires", mainTexture = atlas, color = new Color(0.03f, 0.03f, 0.03f, 0.8f) };
        var greyMesh = new MeshBuilder();
        var blackMesh = new MeshBuilder();
        for (int k = 0, placed = 0; k < 200 && placed < 26; k++)
        {
            int wall = rnd.Next(4);
            float size = 0.35f + (float)rnd.NextDouble() * 1.1f;
            float y = 0.35f + (float)rnd.NextDouble() * (h - 0.6f - size * 0.5f) + size * 0.5f;
            Vector3 c, right;
            Vector3 normal;
            if (wall < 2)
            {
                float x = x0 + 0.5f + (float)rnd.NextDouble() * (x1 - x0 - 1f);
                bool north = wall == 0;
                if (north && (x > x0 + 0.9f && x < x0 + 3.9f || x > liftA - 0.8f && x < liftB + 0.8f)) continue;   // casiers, Ascenseur
                c = new Vector3(x, y, north ? zn - 0.012f : zs + 0.012f);
                normal = north ? Vector3.back : Vector3.forward;
                right = north ? Vector3.left : Vector3.right;
            }
            else
            {
                float zz = zs + 0.5f + (float)rnd.NextDouble() * (hw * 2f - 1f);
                bool west = wall == 2;
                if (Mathf.Abs(zz - z) < 1.1f) continue;   // portes
                c = new Vector3(west ? x0 + 0.012f : x1 - 0.012f, y, zz);
                normal = west ? Vector3.right : Vector3.left;
                right = west ? Vector3.back : Vector3.forward;
            }
            int cell = rnd.Next(4);
            Vector2 uv0 = new Vector2((cell % 2) * 0.5f, (cell / 2) * 0.5f);
            float w = size * (0.7f + (float)rnd.NextDouble() * 0.6f) * 0.5f, hh = size * 0.5f;
            Vector3 up = Vector3.up;
            var mb = rnd.NextDouble() < 0.45 ? blackMesh : greyMesh;
            mb.Quad(c - right * w - up * hh, c + right * w - up * hh, c + right * w + up * hh, c - right * w + up * hh, normal,
                uv0, uv0 + new Vector2(0.5f, 0f), uv0 + new Vector2(0.5f, 0.5f), uv0 + new Vector2(0f, 0.5f));
            placed++;
        }
        if (!greyMesh.IsEmpty) GameArt.MeshObject("TachesGrises", parent, greyMesh.Build("TachesGrises"), grey);
        if (!blackMesh.IsEmpty) GameArt.MeshObject("TachesNoires", parent, blackMesh.Build("TachesNoires"), black);
    }

    static Texture2D stainAtlas;

    // Quatre taches (2 x 2) : une masse irrégulière aux bords rongés, des coulures vers le bas, des moucheture autour.
    static Texture2D StainAtlas()
    {
        if (stainAtlas != null) return stainAtlas;
        const int size = 256, cell = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "TachesMurs", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        var rnd = new System.Random(77);
        for (int k = 0; k < 4; k++)
        {
            int ox = (k % 2) * cell, oy = (k / 2) * cell;
            var blobs = new List<Vector3>();
            int n = 4 + rnd.Next(5);
            for (int b = 0; b < n; b++)
                blobs.Add(new Vector3(40f + (float)rnd.NextDouble() * 48f, 50f + (float)rnd.NextDouble() * 40f, 10f + (float)rnd.NextDouble() * 22f));
            var drips = new List<Vector3>();
            int d = 2 + rnd.Next(4);
            for (int b = 0; b < d; b++) drips.Add(new Vector3(30f + (float)rnd.NextDouble() * 68f, 6f + (float)rnd.NextDouble() * 50f, 1.5f + (float)rnd.NextDouble() * 3f));
            float seed = (float)rnd.NextDouble() * 100f;
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float field = 0f;
                    foreach (var b in blobs)
                    {
                        float dx = x - b.x, dy = y - b.y;
                        field += Mathf.Exp(-(dx * dx + dy * dy) / (b.z * b.z));
                    }
                    // Coulures : sous la masse, de fines traînées verticales qui s'amincissent.
                    foreach (var dr in drips)
                    {
                        if (y > 70f || y < dr.y) continue;
                        float t = (70f - y) / (70f - dr.y);
                        float wdt = dr.z * (1f - t * 0.7f);
                        field += Mathf.Exp(-((x - dr.x) * (x - dr.x)) / (wdt * wdt)) * 0.9f;
                    }
                    float noise = Mathf.PerlinNoise(seed + x * 0.09f, seed + y * 0.09f) * 0.8f + Mathf.PerlinNoise(seed + x * 0.31f, y * 0.31f) * 0.4f;
                    float a = Mathf.Clamp01((field * (0.55f + noise) - 0.45f) * 1.8f);
                    // Bord de la case transparent (aucun bord net).
                    float edge = Mathf.Min(Mathf.Min(x, cell - 1 - x), Mathf.Min(y, cell - 1 - y)) / 8f;
                    a *= Mathf.Clamp01(edge);
                    // Mouchetures.
                    if (rnd.NextDouble() < 0.0015) a = Mathf.Max(a, 0.7f);
                    byte l = (byte)(200 + (int)(noise * 40f));
                    px[(oy + y) * size + ox + x] = new Color32(l, l, l, (byte)(a * 255f));
                }
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return stainAtlas = tex;
    }

    // ---------- Penderies, cintres et costumes vides ----------

    const float RackHeight = 2.3f;

    // Retourne faux si les modèles manquent (l'ancienne penderie est alors construite).
    static bool BuildRacks(Transform parent, float x0, float x1, float zs, System.Action<Vector3, Vector3> box)
    {
        if (Resources.Load<GameObject>("Art/Penderie") == null || Resources.Load<GameObject>("Art/Cintre") == null) return false;
        var holder = new GameObject("Penderies").transform;
        holder.SetParent(parent, false);
        var art = CostumeArt.Load();
        var costumes = art != null ? art.costumes : new CostumeArt.Costume[0];
        var rnd = new System.Random(1958);
        float[] rackX = { x0 + 2.2f, x0 + 5.4f, x0 + 8.6f };
        int next = 0;
        for (int r = 0; r < rackX.Length; r++)
        {
            var rack = GameArt.SpawnModelFloor("Penderie", holder, RackHeight);
            if (rack == null) return false;
            // V0.7.26 (Note 09) : sans la chemise noire et son cintre du modèle Meshy (V0726Setup).
            var bare = Resources.Load<Mesh>("Art/Decor/PenderieVide");
            if (bare != null) foreach (var mf in rack.GetComponentsInChildren<MeshFilter>()) mf.sharedMesh = bare;
            Bounds lb = GameArt.LocalBounds(rack.transform);
            float depth = lb.size.z;
            rack.transform.localPosition = new Vector3(rackX[r], 0f, zs + depth * 0.5f + 0.15f);
            Bounds b = GameArt.LocalBounds(rack.transform);
            box(rack.transform.localPosition + new Vector3(b.center.x, b.size.y * 0.5f, b.center.z), new Vector3(b.size.x, b.size.y, Mathf.Max(0.3f, b.size.z * 0.4f)));
            float railY = b.max.y - b.size.y * 0.035f;
            float railZ = rack.transform.localPosition.z + b.center.z;
            // Trois cintres par penderie (deux sur la dernière), chacun avec le costume vide d'un skin.
            int slots = r == rackX.Length - 1 ? 2 : 3;
            for (int s = 0; s < slots; s++)
            {
                float x = rackX[r] + (slots == 3 ? (s - 1) * 0.46f : (s - 0.5f) * 0.55f) + (float)(rnd.NextDouble() - 0.5) * 0.06f;
                var hangerPivot = new GameObject("Cintre").transform;
                hangerPivot.SetParent(holder, false);
                hangerPivot.localPosition = new Vector3(x, railY, railZ + 0.04f);
                hangerPivot.localRotation = Quaternion.Euler(0f, (float)(rnd.NextDouble() - 0.5) * 8f, (float)(rnd.NextDouble() - 0.5) * 4f);
                var hanger = GameArt.SpawnModel("Cintre", hangerPivot, 0.26f);
                if (hanger != null) hanger.transform.localPosition = Vector3.down * 0.25f;
                if (next < costumes.Length && costumes[next] != null && costumes[next].mesh != null)
                {
                    int skin = next;
                    var c = costumes[next++];
                    var suit = new GameObject("CostumeVide_" + c.name);
                    suit.transform.SetParent(hangerPivot, false);
                    // La base du cou sur la barre du cintre, les épaules à la largeur du cintre.
                    float k = Mathf.Clamp(0.42f / Mathf.Max(0.1f, c.shoulderWidth), 0.75f, 1.05f);
                    suit.transform.localScale = Vector3.one * k;
                    suit.transform.localPosition = new Vector3(0f, -0.2f, 0.03f);
                    suit.AddComponent<MeshFilter>().sharedMesh = c.mesh;
                    var mr = suit.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = c.materials;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    RegisterCostume(skin, suit, new Vector3(x, 0f, rack.transform.localPosition.z), holder);
                }
            }
        }
        return true;
    }
}
