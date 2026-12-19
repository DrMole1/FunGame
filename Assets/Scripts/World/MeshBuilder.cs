using System.Collections.Generic;
using UnityEngine;

// Construction de meshes low-poly : boîtes avec UV en coordonnées monde (texture continue d'un mur à l'autre),
// cônes, disques et sphères.
public class MeshBuilder
{
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector3> normals = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<int> tris = new List<int>();

    public bool IsEmpty => verts.Count == 0;

    // Ajoute un triangle orienté vers 'facing' (l'ordre des sommets est corrigé si besoin).
    void Tri(int a, int b, int c, Vector3 facing)
    {
        Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
        if (Vector3.Dot(n, facing) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else { tris.Add(a); tris.Add(c); tris.Add(b); }
    }

    int Vert(Vector3 p, Vector3 n, Vector2 uv)
    {
        verts.Add(p); normals.Add(n); uvs.Add(uv);
        return verts.Count - 1;
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int i0 = Vert(a, normal, ua), i1 = Vert(b, normal, ub), i2 = Vert(c, normal, uc), i3 = Vert(d, normal, ud);
        Tri(i0, i1, i2, normal);
        Tri(i0, i2, i3, normal);
    }

    // Quad dont les UV sont projetées depuis la position (1 unité de texture = 1/texScale mètres).
    public void WorldQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float texScale)
    {
        Quad(a, b, c, d, normal, Project(a, normal) * texScale, Project(b, normal) * texScale,
            Project(c, normal) * texScale, Project(d, normal) * texScale);
    }

    static Vector2 Project(Vector3 p, Vector3 n)
    {
        Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
        if (an.y >= an.x && an.y >= an.z) return new Vector2(p.x, p.z);
        if (an.x >= an.z) return new Vector2(p.z, p.y);
        return new Vector2(p.x, p.y);
    }

    // Triangle à facette, dans l'ordre de ses sommets.
    public void Facet(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-10f) return;
        n.Normalize();
        int i0 = Vert(a, n, ua), i1 = Vert(b, n, ub), i2 = Vert(c, n, uc);
        tris.Add(i0); tris.Add(i1); tris.Add(i2);
    }

    // Maillage posé par 'matrix', à facettes, avec le même plaquage de texture que les murs (damier continu d'un bloc à l'autre).
    public void WorldMesh(Vector3[] vertices, int[] triangles, Matrix4x4 matrix, float texScale)
    {
        for (int k = 0; k + 2 < triangles.Length; k += 3)
        {
            Vector3 a = matrix.MultiplyPoint3x4(vertices[triangles[k]]), b = matrix.MultiplyPoint3x4(vertices[triangles[k + 1]]), c = matrix.MultiplyPoint3x4(vertices[triangles[k + 2]]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) continue;
            n.Normalize();
            int i0 = Vert(a, n, Project(a, n) * texScale), i1 = Vert(b, n, Project(b, n) * texScale), i2 = Vert(c, n, Project(c, n) * texScale);
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
        }
    }

    // V0.7.20 : comme WorldMesh, mais avec les normales (lissées) du modèle : une surface courbe (voûte, corniche) est éclairée en
    // dégradé au lieu de facette par facette. La texture reste projetée selon la face (continue d'une pièce à l'autre).
    public void WorldMeshSmooth(Vector3[] vertices, int[] triangles, Vector3[] vertexNormals, Matrix4x4 matrix, float texScale)
    {
        if (vertexNormals == null || vertexNormals.Length != vertices.Length)
        {
            WorldMesh(vertices, triangles, matrix, texScale);
            return;
        }
        Matrix4x4 normalMatrix = matrix.inverse.transpose;
        for (int k = 0; k + 2 < triangles.Length; k += 3)
        {
            int ia = triangles[k], ib = triangles[k + 1], ic = triangles[k + 2];
            Vector3 a = matrix.MultiplyPoint3x4(vertices[ia]), b = matrix.MultiplyPoint3x4(vertices[ib]), c = matrix.MultiplyPoint3x4(vertices[ic]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) continue;
            n.Normalize();
            Vector3 na = Smooth(normalMatrix, vertexNormals[ia], n), nb = Smooth(normalMatrix, vertexNormals[ib], n), nc = Smooth(normalMatrix, vertexNormals[ic], n);
            int i0 = Vert(a, na, Project(a, n) * texScale), i1 = Vert(b, nb, Project(b, n) * texScale), i2 = Vert(c, nc, Project(c, n) * texScale);
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
        }
    }

    // V0.7.20 : pan d'un mur rond (centre 'axis') : ses grandes faces (intérieure et extérieure) prennent en chaque sommet la normale
    // du cylindre (horizontale, depuis l'axe) : la lumière glisse d'un pan à l'autre au lieu de changer d'un coup à chaque jonction.
    public void WorldMeshRadial(Vector3[] vertices, int[] triangles, Matrix4x4 matrix, float texScale, Vector3 axis)
    {
        for (int k = 0; k + 2 < triangles.Length; k += 3)
        {
            Vector3 a = matrix.MultiplyPoint3x4(vertices[triangles[k]]), b = matrix.MultiplyPoint3x4(vertices[triangles[k + 1]]), c = matrix.MultiplyPoint3x4(vertices[triangles[k + 2]]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) continue;
            n.Normalize();
            Vector3 g = (a + b + c) / 3f - axis;
            g.y = 0f;
            bool curved = Mathf.Abs(n.y) < 0.5f && g.sqrMagnitude > 1e-6f && Mathf.Abs(Vector3.Dot(n, g.normalized)) > 0.9f;
            Vector3 Radial(Vector3 p)
            {
                if (!curved) return n;
                Vector3 r = p - axis;
                r.y = 0f;
                if (r.sqrMagnitude < 1e-8f) return n;
                r.Normalize();
                return Vector3.Dot(r, n) < 0f ? -r : r;
            }
            int i0 = Vert(a, Radial(a), Project(a, n) * texScale), i1 = Vert(b, Radial(b), Project(b, n) * texScale), i2 = Vert(c, Radial(c), Project(c, n) * texScale);
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
        }
    }

    // Normale du sommet dans le monde ; retournée si elle s'oppose à la face (modèle mal orienté).
    static Vector3 Smooth(Matrix4x4 normalMatrix, Vector3 local, Vector3 face)
    {
        Vector3 w = normalMatrix.MultiplyVector(local);
        if (w.sqrMagnitude < 1e-10f) return face;
        w.Normalize();
        return Vector3.Dot(w, face) < 0f ? -w : w;
    }

    // Boîte alignée sur les axes. 'faces' : masque des faces à générer (bit 0..5 : +X -X +Y -Y +Z -Z).
    public void Box(Vector3 center, Vector3 size, float texScale, int faces = 63)
    {
        Vector3 e = size * 0.5f;
        for (int f = 0; f < 6; f++)
        {
            if ((faces & (1 << f)) == 0) continue;
            Vector3 n = f switch
            {
                0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.up,
                3 => Vector3.down, 4 => Vector3.forward, _ => Vector3.back,
            };
            Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 v = Vector3.Cross(n, u);
            Vector3 c = center + Vector3.Scale(n, e);
            Vector3 eu = Vector3.Scale(u, e), ev = Vector3.Scale(v, e);
            WorldQuad(c - eu - ev, c + eu - ev, c + eu + ev, c - eu + ev, n, texScale);
        }
    }

    // Cône intérieur (toit de chapiteau) : rayures selon l'angle, faces tournées vers l'intérieur.
    // V0.7.12 : outside = true, les faces regardent vers l'extérieur (toile du chapiteau vue du dehors).
    public void InnerCone(Vector3 baseCenter, float radius, float height, int segments, float stripeRepeat, bool outside = false)
    {
        Vector3 apex = baseCenter + Vector3.up * height;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 p0 = baseCenter + new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * radius;
            Vector3 p1 = baseCenter + new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1)) * radius;
            Vector3 mid = (p0 + p1) * 0.5f;
            Vector3 inward = ((baseCenter - mid).normalized * height + Vector3.down * radius).normalized;
            if (outside) inward = -inward;
            float u0 = (float)i / segments * stripeRepeat, u1 = (float)(i + 1) / segments * stripeRepeat;
            int i0 = Vert(p0, inward, new Vector2(u0, 0f));
            int i1 = Vert(p1, inward, new Vector2(u1, 0f));
            int i2 = Vert(apex, inward, new Vector2((u0 + u1) * 0.5f, 1f));
            Tri(i0, i1, i2, inward);
        }
    }

    public void Disc(Vector3 center, float radius, int segments, float texScale)
    {
        int c = Vert(center, Vector3.up, new Vector2(center.x, center.z) * texScale);
        int first = -1, prev = -1;
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 p = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
            int idx = i == segments ? first : Vert(p, Vector3.up, new Vector2(p.x, p.z) * texScale);
            if (i == 0) first = idx;
            if (prev >= 0) Tri(c, prev, idx, Vector3.up);
            prev = idx;
        }
    }

    // Plaque à coins arrondis, centrée sur l'origine, dans le plan XY, d'épaisseur 'depth' selon Z.
    public void RoundedPlate(Vector2 size, float depth, float radius, int cornerSegments)
    {
        radius = Mathf.Min(radius, Mathf.Min(size.x, size.y) * 0.5f);
        float halfX = size.x * 0.5f - radius, halfY = size.y * 0.5f - radius, halfZ = depth * 0.5f;
        var outline = new List<Vector2>();
        var outward = new List<Vector2>();
        // Sens horaire vu de -Z : haut-droite, bas-droite, bas-gauche, haut-gauche.
        var corners = new[] { new Vector2(halfX, halfY), new Vector2(halfX, -halfY), new Vector2(-halfX, -halfY), new Vector2(-halfX, halfY) };
        for (int c = 0; c < 4; c++)
            for (int s = 0; s <= cornerSegments; s++)
            {
                float a = (90f - c * 90f - 90f * s / cornerSegments) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                outline.Add(corners[c] + dir * radius);
                outward.Add(dir);
            }

        void Cap(float z, Vector3 normal)
        {
            int center = Vert(new Vector3(0f, 0f, z), normal, Vector2.zero);
            int first = Vert(new Vector3(outline[0].x, outline[0].y, z), normal, outline[0]);
            int prev = first;
            for (int i = 1; i < outline.Count; i++)
            {
                int next = Vert(new Vector3(outline[i].x, outline[i].y, z), normal, outline[i]);
                Tri(center, prev, next, normal);
                prev = next;
            }
            Tri(center, prev, first, normal);
        }
        Cap(-halfZ, Vector3.back);
        Cap(halfZ, Vector3.forward);

        for (int i = 0; i < outline.Count; i++)
        {
            int j = (i + 1) % outline.Count;
            Vector3 na = outward[i], nb = outward[j], facing = (na + nb).normalized;
            int a = Vert(new Vector3(outline[i].x, outline[i].y, -halfZ), na, Vector2.zero);
            int b = Vert(new Vector3(outline[j].x, outline[j].y, -halfZ), nb, Vector2.zero);
            int c = Vert(new Vector3(outline[j].x, outline[j].y, halfZ), nb, Vector2.zero);
            int d = Vert(new Vector3(outline[i].x, outline[i].y, halfZ), na, Vector2.zero);
            Tri(a, b, c, facing);
            Tri(a, c, d, facing);
        }
    }

    public Mesh Build(string name)
    {
        var mesh = new Mesh { name = name };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Sphère de rayon 0,5 à facettes ; l'avant (+Z) est en u = 0,75.
    // 'back' : profondeur de la moitié arrière (z < 0), en part de celle de la moitié avant.
    public static Mesh UvSphere(int segments, int rings, float back = 1f)
    {
        var mb = new MeshBuilder();
        for (int r = 0; r <= rings; r++)
        {
            float theta = Mathf.PI * r / rings;
            for (int s = 0; s <= segments; s++)
            {
                float phi = Mathf.PI * 2f * s / segments;
                var n = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), -Mathf.Sin(theta) * Mathf.Sin(phi));
                mb.Vert(new Vector3(n.x, n.y, n.z < 0f ? n.z * back : n.z) * 0.5f, n, new Vector2((float)s / segments, 1f - (float)r / rings));
            }
        }
        int row = segments + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * row + s, b = a + 1, c = a + row, d = c + 1;
                Vector3 outward = (mb.verts[a] + mb.verts[d]).normalized;
                if (r != 0) mb.Tri(a, c, b, outward);
                if (r != rings - 1) mb.Tri(b, c, d, outward);
            }
        return mb.Build("LowSphere");
    }
}
