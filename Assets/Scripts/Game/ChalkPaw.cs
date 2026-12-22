using System.Collections.Generic;
using UnityEngine;

// Patte de chien gribouillée à la craie (Super Monticules), avec le même trait que les angles de l'Échiquier (shader FunGame/ChalkLine) :
// contours repassés à main levée et hachures en zigzag. Plusieurs dessins différents se succèdent, comme si on la retraçait sans cesse.
public static class ChalkPaw
{
    const int Drawings = 5;
    const float Fps = 7f;
    // Taille (m) pour laquelle le trait est réglé, et resserrement du tremblement : la patte est bien plus petite qu'un angle de mur.
    const float NominalSize = 0.45f, Tighten = 5f;
    static Mesh[] drawings;
    static Material dim, lit;

    // Contours dans un carré de 1 de côté, les doigts vers +Y.
    static readonly Vector2[] Pad =
    {
        new Vector2(0f, 0.03f), new Vector2(0.13f, -0.04f), new Vector2(0.235f, -0.18f), new Vector2(0.21f, -0.32f), new Vector2(0.09f, -0.345f),
        new Vector2(0f, -0.31f), new Vector2(-0.09f, -0.345f), new Vector2(-0.21f, -0.32f), new Vector2(-0.235f, -0.18f), new Vector2(-0.13f, -0.04f),
    };
    // Doigts : centre, demi-largeur, demi-hauteur, inclinaison (degrés).
    static readonly (Vector2 at, float w, float h, float tilt)[] Toes =
    {
        (new Vector2(-0.335f, 0.06f), 0.08f, 0.125f, 24f), (new Vector2(-0.13f, 0.285f), 0.085f, 0.14f, 7f),
        (new Vector2(0.13f, 0.285f), 0.085f, 0.14f, -7f), (new Vector2(0.335f, 0.06f), 0.08f, 0.125f, -24f),
    };

    // Dessin à montrer en ce moment ; 'seed' : deux pattes voisines ne changent pas en même temps.
    public static Mesh Drawing(float seed)
    {
        if (drawings == null || drawings[0] == null)
        {
            drawings = new Mesh[Drawings];
            for (int k = 0; k < Drawings; k++) drawings[k] = Draw(k);
        }
        return drawings[Mathf.FloorToInt(Time.time * Fps + seed) % Drawings];
    }

    // Craie blanche, encore bien visible dans le noir ; allumée : plus épaisse et éclatante.
    public static Material Chalk(bool on)
    {
        if (dim == null || lit == null)
        {
            dim = Make("PatteCraieEteinte", new Color(1.4f, 1.4f, 1.4f, 1f), 0.8f, 0.0036f);
            lit = Make("PatteCraieAllumee", new Color(2.6f, 2.6f, 2.6f, 1f), 1f, 0.0062f);
        }
        return on ? lit : dim;
    }

    static Material Make(string name, Color color, float dark, float stroke)
    {
        Material chalk = GameArt.ChalkLine;
        var m = chalk != null ? new Material(chalk) : new Material(Shader.Find("Sprites/Default"));
        m.name = name;
        m.SetColor("_Color", color);
        m.SetFloat("_HalfWidth", 0.028f);
        m.SetFloat("_Stroke", stroke);
        m.SetFloat("_Wobble", 0.009f);
        m.SetFloat("_Fps", Fps);
        m.SetFloat("_Dark", dark);
        m.SetFloat("_Pull", 0.07f);
        return m;
    }

    static Mesh Draw(int drawing)
    {
        var rng = new System.Random(719 + drawing * 31);
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector4>();
        var t = new List<int>();
        void Shape(List<Vector2> outline, float spacing)
        {
            Ribbon(Outline(outline, rng), rng, v, n, uv, t);
            // Un ruban par hachure, un peu bombée : un seul ruban se tordrait aux pointes du zigzag.
            var zigzag = Scribble(outline, spacing, rng);
            for (int k = 0; k + 1 < zigzag.Count; k++)
            {
                Vector2 from = zigzag[k], to = zigzag[k + 1], bow = new Vector2(from.y - to.y, to.x - from.x) * Range(rng, -0.05f, 0.05f);
                var line = new List<Vector2>();
                for (int q = 0; q <= 4; q++) line.Add(Vector2.Lerp(from, to, q / 4f) + bow * Mathf.Sin(q * Mathf.PI / 4f));
                Ribbon(line, rng, v, n, uv, t);
            }
        }
        Shape(Smooth(Pad, 8), 0.058f);
        foreach (var (at, w, h, tilt) in Toes)
        {
            var toe = new List<Vector2>();
            float c = Mathf.Cos(tilt * Mathf.Deg2Rad), s = Mathf.Sin(tilt * Mathf.Deg2Rad);
            for (int k = 0; k < 28; k++)
            {
                float a = k * Mathf.PI * 2f / 28f, x = Mathf.Cos(a) * w, y = Mathf.Sin(a) * h;
                toe.Add(at + new Vector2(x * c - y * s, x * s + y * c));
            }
            Shape(toe, 0.05f);
        }
        var mesh = new Mesh { name = "PatteCraie" + drawing };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        // V0.9.2 : seuil d'apparition du shader ChalkLine : 0, toujours visible (sans ce canal, valeur quelconque).
        mesh.SetUVs(3, new List<Vector4>(new Vector4[v.Count]));
        mesh.SetTriangles(t, 0);
        // Les rubans sont élargis par le shader.
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(1.2f, 1.2f, 0.2f));
        return mesh;
    }

    static float Range(System.Random rng, float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

    // Courbe fermée passant par les points.
    static List<Vector2> Smooth(Vector2[] p, int steps)
    {
        var result = new List<Vector2>();
        int count = p.Length;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = p[(i + count - 1) % count], b = p[i], c = p[(i + 1) % count], d = p[(i + 2) % count];
            for (int k = 0; k < steps; k++)
            {
                float x = k / (float)steps;
                result.Add(0.5f * (2f * b + (c - a) * x + (2f * a - 5f * b + 4f * c - d) * x * x + (3f * b - a - 3f * c + d) * x * x * x));
            }
        }
        return result;
    }

    // Le contour est fait d'un geste : plus d'un tour, un peu décalé d'un passage à l'autre.
    static List<Vector2> Outline(List<Vector2> shape, System.Random rng)
    {
        Vector2 center = Vector2.zero;
        foreach (var p in shape) center += p / shape.Count;
        int start = rng.Next(shape.Count), count = Mathf.RoundToInt(shape.Count * Range(rng, 1.15f, 1.5f));
        float from = Range(rng, 0.9f, 1f), to = Range(rng, 1.02f, 1.12f);
        Vector2 shift = new Vector2(Range(rng, -0.008f, 0.008f), Range(rng, -0.008f, 0.008f));
        var path = new List<Vector2>();
        for (int k = 0; k <= count; k++) path.Add(center + shift + (shape[(start + k) % shape.Count] - center) * Mathf.Lerp(from, to, k / (float)count));
        return path;
    }

    // Hachures d'un seul trait en zigzag, d'un bord à l'autre de la forme.
    static List<Vector2> Scribble(List<Vector2> shape, float spacing, System.Random rng)
    {
        float angle = Range(rng, 38f, 58f) * Mathf.Deg2Rad;
        Vector2 along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), across = new Vector2(-along.y, along.x);
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in shape) { float d = Vector2.Dot(p, across); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
        var path = new List<Vector2>();
        bool forward = rng.Next(2) == 0;
        for (float d = lo + spacing * Range(rng, 0.3f, 0.6f); d < hi; d += spacing * Range(rng, 0.4f, 0.62f), forward = !forward)
        {
            float edge = forward ? float.MinValue : float.MaxValue;
            for (int k = 0; k < shape.Count; k++)
            {
                Vector2 p = shape[k], q = shape[(k + 1) % shape.Count];
                float dp = Vector2.Dot(p, across) - d, dq = Vector2.Dot(q, across) - d;
                if (dp > 0f == dq > 0f) continue;
                float x = Vector2.Dot(Vector2.Lerp(p, q, dp / (dp - dq)), along);
                edge = forward ? Mathf.Max(edge, x) : Mathf.Min(edge, x);
            }
            if (Mathf.Abs(edge) < 10f) path.Add(across * d + along * (edge + Range(rng, -0.022f, 0.012f) * (forward ? 1f : -1f)));
        }
        return path;
    }

    // Ruban du shader ChalkLine : direction dans la normale ; distance, côté, graine et longueur dans les coordonnées de texture.
    static void Ribbon(List<Vector2> path, System.Random rng, List<Vector3> v, List<Vector3> n, List<Vector4> uv, List<int> t)
    {
        if (path.Count < 2) return;
        float unit = NominalSize * Tighten, total = 0f, at = 0f, seed = rng.Next(1, 97);
        for (int k = 0; k + 1 < path.Count; k++) total += Vector2.Distance(path[k], path[k + 1]) * unit;
        for (int k = 0; k < path.Count; k++)
        {
            if (k > 0) at += Vector2.Distance(path[k - 1], path[k]) * unit;
            Vector2 dir = (path[Mathf.Min(k + 1, path.Count - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
            int i = v.Count;
            for (int side = -1; side <= 1; side += 2)
            {
                v.Add(path[k]);
                n.Add(dir);
                uv.Add(new Vector4(at, side, seed, total));
            }
            if (k + 1 < path.Count) t.AddRange(new[] { i, i + 1, i + 2, i + 2, i + 1, i + 3 });
        }
    }
}
