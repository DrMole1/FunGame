using System.Collections.Generic;
using UnityEngine;

// V0.7.27 (Notes temporaires) :
// - Note 15 : plancher du Bureau L.I.V. et de l'Ascenseur plus réaliste, vieux et usé : de vraies lattes en relief (chacune
//   légèrement bombée, gondolée et de travers, joints creux entre elles et à leurs bouts décalés), bois rayé, taché et râpé.
// - Note 13 : feuilles du Bureau au format A4 (21 x 29,7 cm), cinq fois plus nombreuses, au sol et sur le bureau. Quand un joueur
//   passe sur une feuille, elle s'envole et retombe plus loin en virevoltant (simulé chez chaque joueur : simple décor).
public static partial class ControlWing
{
    // ---------- Plancher de lattes usées (Note 15) ----------

    const float BoardWidth = 0.15f, BoardGap = 0.005f, BoardBase = 0.006f, BoardDepth = 0.02f, BoardTexLength = 1.6f;

    // Lattes posées dans le rectangle 'origin' + 'across' x [0, width] + 'along' x [0, length] (repère de 'parent', au sol y = 0).
    static void WornFloor(Transform parent, string name, Vector3 origin, Vector3 across, Vector3 along, float width, float length, int seed)
    {
        var rnd = new System.Random(seed);
        var mb = new MeshBuilder();
        int boards = Mathf.Max(1, Mathf.RoundToInt(width / BoardWidth));
        float bw = width / boards;
        for (int b = 0; b < boards; b++)
        {
            float a0 = b * bw + BoardGap * 0.5f, a1 = (b + 1) * bw - BoardGap * 0.5f;
            // Bouts des lattes décalés d'une rangée à l'autre.
            float l = -(float)rnd.NextDouble() * 1.4f;
            while (l < length)
            {
                float piece = 0.9f + (float)rnd.NextDouble() * 1.3f;
                float l0 = l <= 0f ? 0f : l + BoardGap * 0.5f;
                float l1 = l + piece >= length ? length : l + piece - BoardGap * 0.5f;
                if (l1 - l0 > 0.05f) Plank(mb, origin, across, along, a0, a1, l0, l1, rnd);
                l += piece;
            }
        }
        GameArt.MeshObject(name, parent, mb.Build(name), GameArt.Lit("PlancherUse", Color.white, WornBoardTexture(), 0.12f));
    }

    static void Plank(MeshBuilder mb, Vector3 origin, Vector3 across, Vector3 along, float a0, float a1, float l0, float l1, System.Random rnd)
    {
        int rows = Mathf.Max(2, Mathf.CeilToInt((l1 - l0) / 0.3f));
        const int cols = 2;
        // Hauteur propre de la latte, de travers dans les deux sens, bombée (bords relevés), et un peu bosselée.
        float h0 = BoardBase + (float)rnd.NextDouble() * 0.003f;
        float tiltA = ((float)rnd.NextDouble() - 0.5f) * 0.004f, tiltL = ((float)rnd.NextDouble() - 0.5f) * 0.005f;
        float cup = (float)rnd.NextDouble() * 0.0025f;
        bool flip = rnd.NextDouble() < 0.5;
        float vOff = (float)rnd.NextDouble() * 10f, bumpSeed = (float)rnd.NextDouble() * 100f;
        float H(float u, float t)
        {
            float wu = 2f * u - 1f;
            return h0 + tiltA * (u - 0.5f) + tiltL * (t - 0.5f) + cup * wu * wu
                + (Mathf.PerlinNoise(bumpSeed + u * 1.3f, bumpSeed + t * (l1 - l0) * 2.5f) - 0.5f) * 0.003f;
        }
        Vector3 P(float u, float t, float y) => origin + across * Mathf.Lerp(a0, a1, u) + along * Mathf.Lerp(l0, l1, t) + Vector3.up * y;
        Vector2 UV(float u, float t) => new Vector2(flip ? 1f - u : u, Mathf.Lerp(l0, l1, t) / BoardTexLength + vOff);
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0f) mb.Facet(a, b, c, ua, ub, uc);
            else mb.Facet(a, c, b, ua, uc, ub);
        }
        // Dessus, en facettes : le relief accroche la lumière.
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                float u0 = j / (float)cols, u1 = (j + 1) / (float)cols, t0 = i / (float)rows, t1 = (i + 1) / (float)rows;
                Vector3 p00 = P(u0, t0, H(u0, t0)), p10 = P(u1, t0, H(u1, t0)), p11 = P(u1, t1, H(u1, t1)), p01 = P(u0, t1, H(u0, t1));
                Tri(p00, p10, p11, UV(u0, t0), UV(u1, t0), UV(u1, t1), Vector3.up);
                Tri(p00, p11, p01, UV(u0, t0), UV(u1, t1), UV(u0, t1), Vector3.up);
            }
        // Tranches (visibles dans les joints) : bois sale et sombre (le bord de la texture).
        Vector2 edgeUv = new Vector2(0.01f, 0f);
        void Side(float ua, float ta, float ub, float tb, Vector3 outward)
        {
            Vector3 topA = P(ua, ta, H(ua, ta)), topB = P(ub, tb, H(ub, tb)), lowA = P(ua, ta, -BoardDepth), lowB = P(ub, tb, -BoardDepth);
            Tri(topA, topB, lowB, edgeUv, edgeUv, edgeUv, outward);
            Tri(topA, lowB, lowA, edgeUv, edgeUv, edgeUv, outward);
        }
        for (int i = 0; i < rows; i++)
        {
            float t0 = i / (float)rows, t1 = (i + 1) / (float)rows;
            Side(0f, t0, 0f, t1, -across);
            Side(1f, t0, 1f, t1, across);
        }
        for (int j = 0; j < cols; j++)
        {
            float u0 = j / (float)cols, u1 = (j + 1) / (float)cols;
            Side(u0, 0f, u1, 0f, -along);
            Side(u0, 1f, u1, 1f, along);
        }
    }

    static Texture2D wornBoard;

    // Une latte (sa largeur sur u, sa longueur sur v, répétée) : veinage, nœuds, usure claire et râpée, rayures, crasse sur les bords.
    static Texture2D WornBoardTexture()
    {
        if (wornBoard != null) return wornBoard;
        const int w = 64, h = 512;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "LatteUsee", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var px = new Color32[w * h];
        var rnd = new System.Random(1927);
        var knots = new List<Vector3>();
        for (int k = 0; k < 3; k++) knots.Add(new Vector3(12f + (float)rnd.NextDouble() * 40f, (float)rnd.NextDouble() * h, 3f + (float)rnd.NextDouble() * 4f));
        var scratches = new List<(Vector2 a, Vector2 b)>();
        for (int k = 0; k < 40; k++)
        {
            var a = new Vector2((float)rnd.NextDouble() * w, (float)rnd.NextDouble() * h);
            float ang = ((float)rnd.NextDouble() - 0.5f) * 2.2f, len = 6f + (float)rnd.NextDouble() * 30f;
            scratches.Add((a, a + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * len));
        }
        Color light = new Color(0.46f, 0.33f, 0.2f), dark = new Color(0.22f, 0.14f, 0.08f), worn = new Color(0.5f, 0.45f, 0.38f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Veinage le long de la latte, ondulé ; il se resserre autour des nœuds.
                float warp = Mathf.PerlinNoise(x * 0.03f, y * 0.012f) * 14f;
                float kx = 0f;
                foreach (var k in knots)
                {
                    float dy = Mathf.Abs(y - k.y);
                    dy = Mathf.Min(dy, h - dy);
                    kx += Mathf.Exp(-dy * dy / (k.z * k.z * 16f)) * k.z * 2f * Mathf.Sign(x - k.x);
                }
                float grain = Mathf.Sin((x + warp + kx) * 0.9f) * 0.5f + 0.5f;
                grain = grain * 0.45f + Mathf.PerlinNoise(x * 0.4f, y * 0.03f) * 0.55f;
                Color c = Color.Lerp(light, dark, grain);
                // Nœuds : anneaux sombres.
                foreach (var k in knots)
                {
                    float dy = Mathf.Abs(y - k.y);
                    dy = Mathf.Min(dy, h - dy);
                    float r = Mathf.Sqrt((x - k.x) * (x - k.x) + dy * dy * 0.35f);
                    if (r < k.z * 2.2f) c = Color.Lerp(c, dark * 0.7f, Mathf.Clamp01(1f - r / (k.z * 2.2f)) * (0.6f + 0.4f * Mathf.Sin(r * 2.2f)));
                }
                // Usure : grandes plages râpées, plus claires et ternes.
                float wear = Mathf.Clamp01((Mathf.PerlinNoise(x * 0.05f + 7f, y * 0.01f + 3f) - 0.45f) * 2.2f);
                c = Color.Lerp(c, worn, wear * 0.55f * (0.7f + Mathf.PerlinNoise(x * 0.5f, y * 0.5f) * 0.6f));
                // Taches de crasse.
                float dirt = Mathf.Clamp01((Mathf.PerlinNoise(x * 0.08f + 40f, y * 0.04f + 11f) - 0.6f) * 3f);
                c *= 1f - dirt * 0.4f;
                // Bords encrassés.
                int edge = Mathf.Min(x, w - 1 - x);
                if (edge < 4) c *= 0.45f + edge * 0.12f;
                px[y * w + x] = c;
            }
        // Rayures claires.
        foreach (var (a, b) in scratches)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)Mathf.Max(1, steps));
                int x = Mathf.RoundToInt(p.x), y = ((Mathf.RoundToInt(p.y) % h) + h) % h;
                if (x < 4 || x >= w - 4) continue;
                Color c = px[y * w + x];
                px[y * w + x] = Color.Lerp(c, new Color(0.62f, 0.55f, 0.45f), 0.45f);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return wornBoard = tex;
    }

    // ---------- Feuilles A4 du Bureau (Note 13) ----------

    const float SheetWidth = 0.21f, SheetLength = 0.297f;
    const int FloorSheets = 80, DeskSheets = 20;

    // 'area' : le sol où elles peuvent tomber (repère de 'office') ; 'desk' : le dessus du bureau (taille nulle : pas de bureau) ;
    // 'avoid' : meubles au sol (on n'y pose pas de feuille).
    static void ScatterSheets(Transform office, Rect area, Bounds desk, List<Rect> avoid, System.Random rnd)
    {
        var holder = new GameObject("FeuillesA4").transform;
        holder.SetParent(office, false);
        Mesh mesh = SheetMesh();
        Material mat = GameArt.Lit("FeuilleA4Grisee", new Color(0.6f, 0.6f, 0.58f), SheetTexture(), 0.05f);
        var sheets = new List<Transform>();
        Rect inner = new Rect(area.xMin + 0.2f, area.yMin + 0.2f, area.width - 0.4f, area.height - 0.4f);
        for (int k = 0, tries = 0; k < FloorSheets && tries < FloorSheets * 20; tries++)
        {
            var p = new Vector2(inner.xMin + (float)rnd.NextDouble() * inner.width, inner.yMin + (float)rnd.NextDouble() * inner.height);
            if (avoid.Exists(r => r.Contains(p))) continue;
            float y = 0.017f + (k % 24) * 0.0004f;
            sheets.Add(Sheet(holder, mesh, mat, new Vector3(p.x, y, p.y), (float)rnd.NextDouble() * 360f));
            k++;
        }
        if (desk.size.x > 0.1f)
            for (int k = 0; k < DeskSheets; k++)
            {
                float y = desk.max.y + 0.002f + k * 0.0004f;
                var at = new Vector3(desk.center.x + ((float)rnd.NextDouble() - 0.5f) * desk.size.x * 0.65f, y,
                    desk.center.z + ((float)rnd.NextDouble() - 0.5f) * desk.size.z * 0.6f);
                sheets.Add(Sheet(holder, mesh, mat, at, (float)rnd.NextDouble() * 360f));
            }
        var fly = holder.gameObject.AddComponent<FlyingSheets>();
        fly.Init(office, sheets, area, (float)rnd.NextDouble());
    }

    static Transform Sheet(Transform parent, Mesh mesh, Material mat, Vector3 at, float yaw)
    {
        var go = new GameObject("Feuille");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    static Mesh sheetMesh;

    // Feuille A4 à peine gondolée (coins un peu relevés), visible des deux côtés.
    static Mesh SheetMesh()
    {
        if (sheetMesh != null) return sheetMesh;
        var mb = new MeshBuilder();
        const int nx = 2, nz = 3;
        Vector3 P(int i, int j)
        {
            float u = i / (float)nx, v = j / (float)nz;
            float cu = 2f * u - 1f, cv = 2f * v - 1f;
            return new Vector3((u - 0.5f) * SheetWidth, (cu * cu * cv * cv) * 0.004f + cv * 0.0015f, (v - 0.5f) * SheetLength);
        }
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
                Vector2 ua = new Vector2(i / (float)nx, j / (float)nz), ub = new Vector2((i + 1) / (float)nx, j / (float)nz),
                    uc = new Vector2((i + 1) / (float)nx, (j + 1) / (float)nz), ud = new Vector2(i / (float)nx, (j + 1) / (float)nz);
                // Dessus (texte) puis dessous (verso blanc : bord de la texture).
                mb.Facet(a, d, c, ua, ud, uc);
                mb.Facet(a, c, b, ua, uc, ub);
                Vector2 blank = new Vector2(0.02f, 0.02f);
                mb.Facet(a, c, d, blank, blank, blank);
                mb.Facet(a, b, c, blank, blank, blank);
            }
        return sheetMesh = mb.Build("FeuilleA4");
    }

    static Texture2D sheetTex;

    // Papier vieilli : fond légèrement jauni et taché, bords plus sombres, lignes de texte dactylographié effacé.
    static Texture2D SheetTexture()
    {
        if (sheetTex != null) return sheetTex;
        const int w = 128, h = 181;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "FeuilleA4", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        var rnd = new System.Random(1985);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.08f + Mathf.PerlinNoise(x * 0.3f + 9f, y * 0.3f) * 0.04f;
                int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                float age = edge < 8 ? (8 - edge) * 0.02f : 0f;
                Color c = new Color(0.9f, 0.88f, 0.82f) * (1f - n - age);
                px[y * w + x] = c;
            }
        // Lignes de texte : des mots (petits blocs gris) de longueurs variées ; un titre plus marqué en haut.
        for (int line = 0, y = h - 22; y > 18; line++, y -= 6)
        {
            int x = 14, end = line % 9 == 8 ? 50 + rnd.Next(40) : w - 14;
            float ink = line == 0 ? 0.25f : 0.42f + (float)rnd.NextDouble() * 0.15f;
            if (line == 0) end = 70;
            while (x < end)
            {
                int word = 3 + rnd.Next(12);
                for (int xx = x; xx < Mathf.Min(x + word, end); xx++)
                    for (int yy = y; yy < y + 3; yy++)
                        if (rnd.NextDouble() < 0.8) px[yy * w + xx] = Color.Lerp(px[yy * w + xx], new Color(ink, ink, ink * 1.05f), 0.75f);
                x += word + 2 + rnd.Next(2);
            }
            if (line == 0) y -= 4;
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return sheetTex = tex;
    }
}

// V0.7.27 (Note 13) : feuilles du Bureau L.I.V. Quand un joueur (local ou distant) passe sur une feuille, elle s'envole, poussée
// loin de lui, virevolte en planant et retombe à plat sur le sol du Bureau. Simulé chez chaque joueur, sans réseau.
public class FlyingSheets : MonoBehaviour
{
    const float KickRadius = 0.42f, FeetBelowCenter = 0.9f, FeetTolerance = 0.35f, Gravity = 3.2f, Drag = 1.4f, Cooldown = 0.6f;
    const float FloorY = 0.017f, Margin = 0.15f;

    Transform office;
    Transform[] sheets;
    Vector3[] velocity, spin;
    float[] phase, readyAt;
    bool[] flying;
    Rect area;
    float seed;
    int airborne;

    public void Init(Transform officeRoot, List<Transform> list, Rect floorArea, float randomSeed)
    {
        office = officeRoot;
        sheets = list.ToArray();
        int n = sheets.Length;
        velocity = new Vector3[n];
        spin = new Vector3[n];
        phase = new float[n];
        readyAt = new float[n];
        flying = new bool[n];
        area = floorArea;
        seed = randomSeed;
    }

    void Update()
    {
        if (sheets == null || office == null) return;
        // Les joueurs : leurs pieds, dans le repère du Bureau.
        foreach (var p in PlayerPresence.All)
        {
            if (p == null || !p.isActiveAndEnabled || !p.Alive) continue;
            Vector3 feet = office.InverseTransformPoint(p.Position) + Vector3.down * FeetBelowCenter;
            if (feet.x < area.xMin - 1f || feet.x > area.xMax + 1f || feet.z < area.yMin - 1f || feet.z > area.yMax + 1f) continue;
            for (int i = 0; i < sheets.Length; i++)
            {
                if (flying[i] || Time.time < readyAt[i]) continue;
                Vector3 s = sheets[i].localPosition;
                if (Mathf.Abs(feet.y - s.y) > FeetTolerance) continue;
                Vector2 d = new Vector2(s.x - feet.x, s.z - feet.z);
                if (d.sqrMagnitude > KickRadius * KickRadius) continue;
                Kick(i, d);
            }
        }
        if (airborne == 0) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        for (int i = 0; i < sheets.Length; i++)
        {
            if (!flying[i]) continue;
            Transform t = sheets[i];
            Vector3 v = velocity[i];
            v.y -= Gravity * dt;
            v *= Mathf.Exp(-Drag * dt);
            phase[i] += dt;
            // Elle plane en se balançant de côté.
            Vector3 flutter = new Vector3(Mathf.Sin(phase[i] * 5.3f + i), 0f, Mathf.Cos(phase[i] * 4.1f + i * 1.7f)) * 0.35f;
            Vector3 pos = t.localPosition + (v + flutter * Mathf.Clamp01(-v.y)) * dt;
            // Les murs du Bureau.
            if (pos.x < area.xMin + Margin || pos.x > area.xMax - Margin) { v.x = -v.x * 0.3f; pos.x = Mathf.Clamp(pos.x, area.xMin + Margin, area.xMax - Margin); }
            if (pos.z < area.yMin + Margin || pos.z > area.yMax - Margin) { v.z = -v.z * 0.3f; pos.z = Mathf.Clamp(pos.z, area.yMin + Margin, area.yMax - Margin); }
            velocity[i] = v;
            t.localRotation = Quaternion.Euler(spin[i] * dt) * t.localRotation;
            if (v.y < 0f && pos.y <= FloorY + (i % 24) * 0.0004f)
            {
                // Posée à plat.
                pos.y = FloorY + (i % 24) * 0.0004f;
                t.localRotation = Quaternion.Euler(0f, t.localEulerAngles.y, 0f);
                flying[i] = false;
                readyAt[i] = Time.time + Cooldown;
                airborne--;
            }
            t.localPosition = pos;
        }
    }

    void Kick(int i, Vector2 away)
    {
        Vector2 dir = away.sqrMagnitude > 1e-4f ? away.normalized : Random.insideUnitCircle.normalized;
        dir = (Vector2)(Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f)) * dir);
        float speed = Random.Range(1.4f, 2.8f);
        velocity[i] = new Vector3(dir.x * speed, Random.Range(2.2f, 3.6f), dir.y * speed);
        spin[i] = new Vector3(Random.Range(-420f, 420f), Random.Range(-260f, 260f), Random.Range(-420f, 420f));
        phase[i] = Random.Range(0f, 6f) + seed;
        flying[i] = true;
        airborne++;
    }
}
