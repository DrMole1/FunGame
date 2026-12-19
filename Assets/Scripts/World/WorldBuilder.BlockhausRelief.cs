using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// V0.8.9 : relief de la façade du Blockhaus sur le ravin. Toute la façade grise est couverte de blocs de béton (le gris de la façade),
// de 2 à 4 m de large et de haut, en saillie de 1 à 2 m, du fond du ravin à son plafond, sauf les fenêtres (vraies et factices) et
// les départs des ponts :
// - à chaque palier de 10 m : une bande de blocs pleins sous les fenêtres (jusqu'à leur appui), des piliers entre les fenêtres (de
//   l'appui au linteau ; 1,64 m de large : la place entre deux fenêtres voisines), puis une bande lisse de 0,7 m au-dessus des
//   fenêtres (les néons des vraies fenêtres y restent visibles) ;
// - les bandes pleines sont découpées en rangées (2 à 4 m de haut), chaque rangée en blocs (2 à 4 m de large) le long de tout le pan
//   de façade (les joints ne s'alignent pas d'un étage à l'autre) ;
// - sous et autour d'un départ de pont, rien sur 3,5 m de large et 2,5 m sous le seuil (le pont, son tablier qui ploie) ;
// - les blocs à portée des étages (de -15 à +30 m) sont solides : on peut s'y tenir en sortant par une fenêtre.
// Ombre simulée : la façade est en béton lumineux (visible de loin sans éclairage) ; les faces avant des blocs le reprennent, leurs
// dessus, côtés et dessous sont de plus en plus sombres, pour que le relief se lise même dans le noir. Un seul maillage et un seul
// matériau : sa texture réunit quatre fois le béton, à quatre luminosités (une case par sorte de face). Le maillage ne porte pas le
// préfixe "Z<zone>_" : seulement redécoupé en blocs de 10 m par étage (comme la façade), pas recoupé autour des lampes (des milliers
// de morceaux sinon).
public static partial class WorldBuilder
{
    const float ReliefMin = 2f, ReliefMax = 4f, ReliefDepthMin = 1f, ReliefDepthMax = 2f;
    // Fenêtre (vraie ou factice) et son encadrement, de chaque côté du centre de la cellule ; appui et linteau, au-dessus de l'étage.
    const float ReliefWindowHalf = 1.68f, ReliefSill = 0.82f, ReliefLintel = 3.98f, ReliefGrooveTop = 4.7f;
    // Départ d'un pont : demi-largeur dégagée, profondeur dégagée sous le seuil.
    const float ReliefBridgeHalf = 1.75f, ReliefBridgeBelow = 2.5f;
    // Blocs solides (à portée des joueurs qui sortent par une fenêtre).
    const float ReliefSolidLow = -15f, ReliefSolidHigh = 30f;

    // Pan de façade grise : un côté d'une cellule du ravin ('d' : vers le Blockhaus), de 'lo' à 'hi' le long du pan (repère monde).
    internal struct FacadePiece { public Vector2Int cell; public int d; public float lo, hi, center; }

    static void BuildFacadeRelief(Maze m, BlockhausPlan plan, Kit kit, List<FacadePiece> pieces, Transform root)
    {
        if (pieces.Count == 0) return;
        // Tirage à part (la zone et le premier pan) : le reste du Blockhaus garde le même tirage qu'avant.
        var rnd = new System.Random(m.zone * 7919 + pieces[0].cell.x * 131 + pieces[0].cell.y * 17 + 5);
        var relief = new MeshBuilder();

        // Pans d'un même plan (même direction, même ligne de la grille), contigus : un pan continu de façade.
        var runs = pieces.GroupBy(p => (p.d, p.d < 2 ? p.cell.x + (p.d == 0 ? 1 : 0) : p.cell.y + (p.d == 2 ? 1 : 0)));
        foreach (var line in runs)
        {
            var sorted = line.OrderBy(p => p.center).ToList();
            int start = 0;
            for (int k = 1; k <= sorted.Count; k++)
            {
                if (k < sorted.Count && sorted[k].center - sorted[k - 1].center < Cell + 0.01f) continue;
                BuildFacadeRun(m, plan, sorted.GetRange(start, k - start), rnd, kit, relief);
                start = k;
            }
        }
        if (!relief.IsEmpty) GameArt.MeshObject("ReliefFacade_Z" + m.zone, root, relief.Build("ReliefFacade"), ReliefConcrete);
    }

    static void BuildFacadeRun(Maze m, BlockhausPlan plan, List<FacadePiece> run, System.Random rnd, Kit kit,
        MeshBuilder relief)
    {
        int d = run[0].d;
        Vector3 dir = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(DJ[d], 0f, DI[d]);
        Vector3 c0 = m.Center(run[0].cell.x, run[0].cell.y);
        // Plan de la façade (face du mur côté ravin) ; position le long du pan : produit scalaire avec 'side'.
        Vector3 plane = c0 + dir * (Cell * 0.5f - Wall * 0.5f);
        plane -= side * Vector3.Dot(plane, side);
        // V0.8.9 : 1 cm en retrait des bouts du pan (aux angles, le flanc du dernier bloc tombait dans le plan du mur perpendiculaire).
        float runLo = run[0].lo + 0.01f, runHi = run[run.Count - 1].hi - 0.01f;

        // Zones à laisser libres (départs des ponts), dans le repère (le long du pan, hauteur).
        var keepClear = new List<Rect>();
        foreach (var p in run)
            for (int s = 0; s < plan.storeys.Length; s++)
                if (plan.storeys[s].wallHoles.TryGetValue(EdgeKey(p.cell.x, p.cell.y, p.d), out var hole) && hole.low < 0.01f)
                    keepClear.Add(Rect.MinMaxRect(p.center - ReliefBridgeHalf, StoreyLevels[s] - ReliefBridgeBelow, p.center + ReliefBridgeHalf, StoreyLevels[s] + ReliefLintel));

        void Block(float u0, float u1, float v0, float v1)
        {
            if (u1 - u0 < 0.3f || v1 - v0 < 0.3f) return;
            float depth = Mathf.Lerp(ReliefDepthMin, ReliefDepthMax, (float)rnd.NextDouble());
            // Le dos du bloc entre de 5 cm dans le mur (aucun jour entre eux).
            const float embed = 0.05f;
            Vector3 center = plane + side * ((u0 + u1) * 0.5f) + Vector3.up * ((v0 + v1) * 0.5f) - dir * ((depth - embed) * 0.5f);
            float across = depth + embed, along = u1 - u0;
            Vector3 size = d < 2 ? new Vector3(across, v1 - v0, along) : new Vector3(along, v1 - v0, across);
            Vector3 e = size * 0.5f;
            // Face de normale 'n' (axes 'a' et 'b' dans son plan), dans la case 'tile' de la texture.
            void Face(Vector3 n, Vector3 a, Vector3 b, int tile)
            {
                Vector3 fc = center + Vector3.Scale(n, e);
                Vector3 ea = Vector3.Scale(a, e), eb = Vector3.Scale(b, e);
                // Le béton garde sa taille (une case = 4 m) ; un endroit de la case au hasard pour chaque face.
                float su = Mathf.Min(1f, ea.magnitude * 2f / 4f), sv = Mathf.Min(1f, eb.magnitude * 2f / 4f);
                float ou = (float)rnd.NextDouble() * (1f - su), ov = (float)rnd.NextDouble() * (1f - sv);
                Vector2 Uv(float u, float v)
                {
                    const float inset = 2f / 256f, span = 0.5f - 2f * inset;
                    return new Vector2((tile % 2) * 0.5f + inset + (ou + u * su) * span, (tile / 2) * 0.5f + inset + (ov + v * sv) * span);
                }
                relief.Quad(fc - ea - eb, fc + ea - eb, fc + ea + eb, fc - ea + eb, n, Uv(0f, 0f), Uv(1f, 0f), Uv(1f, 1f), Uv(0f, 1f));
            }
            // Avant (vers le ravin), dessus, côtés, dessous ; le dos (contre le mur) n'est pas dessiné.
            Face(-dir, side, Vector3.up, 0);
            Face(Vector3.up, side, dir, 1);
            Face(side, dir, Vector3.up, 2);
            Face(-side, dir, Vector3.up, 2);
            Face(Vector3.down, side, dir, 3);
            if (v1 > ReliefSolidLow && v0 < ReliefSolidHigh && center.x > m.origin.x && center.x < m.origin.x + m.N * Cell) kit.Collider(center, size);
        }

        // Bande pleine : rangées de 2 à 4 m, chacune découpée en blocs de 2 à 4 m, hors des zones libres.
        void Band(float v0, float v1)
        {
            if (v1 - v0 < 0.3f) return;
            float v = v0;
            foreach (float h in Partition(v1 - v0, rnd))
            {
                float r0 = v, r1 = v + h;
                v = r1;
                var spans = new List<(float, float)> { (runLo, runHi) };
                foreach (Rect k in keepClear)
                {
                    if (k.yMax <= r0 || k.yMin >= r1) continue;
                    var cut = new List<(float, float)>();
                    foreach (var (a, b) in spans)
                    {
                        if (k.xMax <= a || k.xMin >= b) { cut.Add((a, b)); continue; }
                        if (k.xMin > a) cut.Add((a, k.xMin));
                        if (k.xMax < b) cut.Add((k.xMax, b));
                    }
                    spans = cut;
                }
                foreach (var (a, b) in spans)
                {
                    float u = a;
                    foreach (float w in Partition(b - a, rnd)) { Block(u, u + w, r0, r1); u += w; }
                }
            }
        }

        // Paliers de 10 m, du fond du ravin à son plafond : une rangée de fenêtres par palier (à 'level' + 1 m).
        float bandFrom = -RavineReach;
        for (float level = -RavineReach; level + WindowHigh <= RavineReach + 0.01f; level += StoreyHeight)
        {
            Band(bandFrom, level + ReliefSill);
            // Piliers entre les fenêtres (et aux deux bouts du pan).
            for (int k = 0; k <= run.Count; k++)
            {
                float a = k == 0 ? runLo : run[k - 1].center + ReliefWindowHalf;
                float b = k == run.Count ? runHi : run[k].center - ReliefWindowHalf;
                Block(a, b, level + ReliefSill, level + ReliefLintel);
            }
            bandFrom = level + ReliefGrooveTop;
        }
        Band(bandFrom, RavineReach);
    }

    // 'length' découpée en parts de 2 à 4 m (au hasard) ; plus courte que 2 m : une seule part.
    static List<float> Partition(float length, System.Random rnd)
    {
        var parts = new List<float>();
        if (length < ReliefMin) { parts.Add(length); return parts; }
        int nMin = Mathf.CeilToInt(length / ReliefMax - 0.0001f), nMax = Mathf.FloorToInt(length / ReliefMin + 0.0001f);
        int n = nMin + rnd.Next(Mathf.Max(1, nMax - nMin + 1));
        n = Mathf.Clamp(n, nMin, Mathf.Max(nMin, nMax));
        for (int i = 0; i < n; i++) parts.Add(length / n);
        // Écarts au hasard, deux parts à la fois (la somme ne change pas), sans sortir de 2 à 4 m.
        for (int i = 0; i + 1 < n; i++)
        {
            float room = Mathf.Min(Mathf.Min(parts[i] - ReliefMin, ReliefMax - parts[i]), Mathf.Min(parts[i + 1] - ReliefMin, ReliefMax - parts[i + 1]));
            float shift = (float)(rnd.NextDouble() * 2.0 - 1.0) * Mathf.Max(0f, room);
            parts[i] += shift;
            parts[i + 1] -= shift;
        }
        return parts;
    }

    // Béton lumineux des blocs : quatre cases de 128 px (avant, dessus, côtés, dessous), du même béton de plus en plus sombre ; même
    // couleur et même lueur que la façade (VisibleConcrete).
    static Material reliefConcrete;
    static Material ReliefConcrete
    {
        get
        {
            if (reliefConcrete != null) return reliefConcrete;
            const int tileSize = 128;
            float[] shade = { 1f, 0.8f, 0.6f, 0.38f };
            var atlas = new Texture2D(tileSize * 2, tileSize * 2, TextureFormat.RGB24, true) { name = "BetonRelief", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[tileSize * tileSize * 4];
            var rnd = new System.Random(11);
            float ox = (float)rnd.NextDouble() * 100f, oy = (float)rnd.NextDouble() * 100f;
            for (int y = 0; y < tileSize; y++)
                for (int x = 0; x < tileSize; x++)
                {
                    // Béton : bruit à plusieurs octaves autour de 0,75 (comme celui des plafonds gris).
                    float n = 0f, amp = 0.5f, freq = 4f / tileSize;
                    for (int o = 0; o < 4; o++) { n += amp * Mathf.PerlinNoise(x * freq + ox, y * freq + oy); amp *= 0.5f; freq *= 2f; }
                    float v = 0.75f + (n - 0.47f) * 0.4f;
                    for (int t = 0; t < 4; t++)
                    {
                        float g = v * shade[t];
                        px[((t / 2) * tileSize + y) * tileSize * 2 + (t % 2) * tileSize + x] = new Color(g, g, g);
                    }
                }
            atlas.SetPixels(px);
            atlas.Apply(true, true);
            Material grey = GreyCeiling;
            var mat = new Material(GameArt.Emissive("BetonRelief", Color.white, Color.white)) { name = "BetonRelief" };
            mat.mainTexture = atlas;
            mat.color = grey.color;
            mat.SetTexture("_EmissionMap", atlas);
            mat.SetColor("_EmissionColor", new Color(0.3f, 0.3f, 0.3f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return reliefConcrete = mat;
        }
    }
}
