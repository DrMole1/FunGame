using System.Collections.Generic;
using UnityEngine;

// V0.7.25 (11.4) : Blockhaus.
// - Ampoules (A, Meshy) : nues, pendues au plafond par leur câble noir, elles éclairent comme un néon et se balancent légèrement ;
//   une tout en haut de chaque cage d'escalier, une dans chaque pièce fermée et dans chaque pièce qui n'a qu'une seule entrée.
// - Horloges (H, Meshy) : dans les pièces seulement, au sol contre un mur, 3 au plus par Blockhaus (BlockClock).
// - Vieux téléphones (VT, Meshy) : sur 10 % des tables et 15 % des commodes ; dans 5 % des Blockhaus, l'un d'eux est piégé (EE5).
// - Cages d'escalier (Notes 03 et 04) : moquette sur les paliers, et un seuil sous chaque passage vers les pièces voisines (plus de
//   trou entre un palier et la pièce ou le couloir d'à côté).
public static partial class WorldBuilder
{
    const int MaxClocksPerBlockhaus = 3;
    const double ClockChance = 0.07, PhoneOnTable = 0.1, PhoneOnCommode = 0.15, TrappedPhoneChance = 0.05;
    // V0.7.26 (Note 06) : ampoule 3 fois plus grosse (0,3 -> 0,9 m), câble raccourci pour qu'elle reste au-dessus des têtes.
    // V0.7.27 (Note 07) : ampoule à filament de 0,6 m sous une douille de 0,14 m (voir FilamentBulbParts).
    const float BulbCable = 0.4f, ClockHeight = 2.1f, PhoneSize = 0.32f * 1.8f;   // V0.7.27 (Note 05) : téléphones 1,8 fois plus gros

    // ---------- Ampoules ----------

    // V0.7.26 : aussi au plafond du Bureau L.I.V. ('alwaysFlicker' : lumière vacillante).
    public static FlickerLight AddBulb(Transform parent, Vector3 ceilingPos, System.Random rnd, bool alwaysFlicker = false)
    {
        var mount = new GameObject("Ampoule").transform;
        mount.SetParent(parent, false);
        mount.SetPositionAndRotation(ceilingPos, Quaternion.Euler(0f, Rand(rnd, 0f, 360f), 0f));
        var swing = new GameObject("Balancier").transform;
        swing.SetParent(mount, false);
        swing.gameObject.AddComponent<SwingingBulb>().Init(rnd);
        Material black = GameArt.Lit("CableAmpoule", new Color(0.02f, 0.02f, 0.02f), null, 0.3f);
        var cable = GameArt.Prim(PrimitiveType.Cylinder, swing, Vector3.down * (BulbCable * 0.5f), new Vector3(0.012f, BulbCable * 0.5f, 0.012f), black);
        cable.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Material glowMat = GameArt.Unlit("AmpouleLumineuse", new Color(1f, 1f, 0.96f));
        Renderer glow;
        Vector3 bulbAt;
        // V0.7.27 (Note 07) : plus de sphère blanche lumineuse. Une douille noire au bout du câble, et une vraie ampoule à filament
        // (Meshy), culot en haut, au verre transparent : seul le filament, à l'intérieur, brille en blanc.
        var parts = FilamentBulbParts();
        if (parts.glass != null)
        {
            var socket = GameArt.Prim(PrimitiveType.Cylinder, swing, Vector3.down * (BulbCable + SocketHeight * 0.5f),
                new Vector3(SocketWidth, SocketHeight * 0.5f, SocketWidth), black);
            socket.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var ring = GameArt.Prim(PrimitiveType.Cylinder, swing, Vector3.down * (BulbCable + SocketHeight * 0.2f),
                new Vector3(SocketWidth * 1.18f, 0.012f, SocketWidth * 1.18f), black);
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Le modèle (culot en bas) est retourné : son culot entre dans la douille.
            Bounds mb = parts.bounds;
            float k = FilamentBulbHeight / mb.size.y;
            var bulbRoot = new GameObject("AmpouleFilament").transform;
            bulbRoot.SetParent(swing, false);
            bulbRoot.localPosition = Vector3.down * (BulbCable + SocketHeight - 0.01f);
            bulbRoot.localRotation = Quaternion.Euler(180f, 0f, 0f);
            bulbRoot.localScale = Vector3.one * k;
            Vector3 offset = new Vector3(-mb.center.x, -mb.min.y, -mb.center.z);
            var glassGo = GameArt.MeshObject("Verre", bulbRoot, parts.glass, parts.glassMat);
            glassGo.transform.localPosition = offset;
            glassGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var capGo = GameArt.MeshObject("Culot", bulbRoot, parts.cap, parts.capMat);
            capGo.transform.localPosition = offset;
            capGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Filament : des tiges de support qui descendent du culot, et une couronne en zigzag lumineuse accrochée à leurs pointes, au
            // cœur du verre (visible sous tous les angles, l'ampoule tourne sur elle-même).
            float top = BulbCable + SocketHeight - 0.01f + FilamentBulbHeight * CapFraction;
            float glassH = FilamentBulbHeight * (1f - CapFraction);
            float fy = top + glassH * 0.45f, half = FilamentBulbHeight * 0.075f;
            var wires = new MeshBuilder();
            var filament = new MeshBuilder();
            const int zig = 16, posts = 4;
            Vector3 Ring(int i, float r) => new Vector3(Mathf.Cos(i * Mathf.PI * 2f / zig) * r, -fy + (i % 2 == 0 ? 0f : 0.02f), Mathf.Sin(i * Mathf.PI * 2f / zig) * r);
            Beam(wires, Vector3.down * top, Vector3.down * (fy + 0.01f), 0.005f);
            for (int p = 0; p < posts; p++) Beam(wires, Vector3.down * (top + 0.02f), Ring(p * zig / posts, half * 0.6f), 0.0035f);
            for (int i = 0; i < zig; i++) Beam(filament, Ring(i, half * 0.6f), Ring((i + 1) % zig, half * 0.6f), 0.006f);
            var wireGo = GameArt.MeshObject("TigesFilament", swing, wires.Build("TigesFilament"), GameArt.Lit("TigeFilament", new Color(0.35f, 0.35f, 0.34f), null, 0.6f));
            wireGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var filGo = GameArt.MeshObject("Filament", swing, filament.Build("Filament"), GameArt.Unlit("FilamentAllume", new Color(1f, 1f, 0.97f)));
            filGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow = filGo.GetComponent<Renderer>();
            bulbAt = Vector3.down * fy;
        }
        else
        {
            var socket = GameArt.Prim(PrimitiveType.Cylinder, swing, Vector3.down * (BulbCable + 0.04f), new Vector3(0.05f, 0.04f, 0.05f), black);
            socket.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bulbAt = Vector3.down * (BulbCable + 0.13f);
            var ball = GameArt.Prim(PrimitiveType.Sphere, swing, bulbAt, new Vector3(0.09f, 0.12f, 0.09f), glowMat);
            glow = ball.GetComponent<Renderer>();
        }
        var l = AddLight(swing, bulbAt + Vector3.down * 0.15f, new Color(0.95f, 0.95f, 0.92f), 1.2f * LampDim, 9f * LampReach);
        var flicker = swing.gameObject.AddComponent<FlickerLight>();
        flicker.Init(l, glow, alwaysFlicker || rnd.NextDouble() < 0.15);
        // V0.8.5 : ses grésillements suivent le son Ampoule_Clignote.
        flicker.MakeBulb();
        return flicker;
    }

    // V0.7.27 (Note 07) : ampoule à filament (Meshy, Resources/Art/AmpouleFilament). Le maillage est coupé en deux : le culot de laiton
    // (le bas du modèle, opaque) et le verre (transparent : matériau AmpouleFilament en mode Fade).
    const float FilamentBulbHeight = 0.6f, CapFraction = 0.235f, SocketHeight = 0.14f, SocketWidth = 0.09f;
    static (Mesh glass, Mesh cap, Material glassMat, Material capMat, Bounds bounds) filamentBulb;
    static bool filamentBulbMissing;

    static (Mesh glass, Mesh cap, Material glassMat, Material capMat, Bounds bounds) FilamentBulbParts()
    {
        // Maillages créés au premier appel ; recréés s'ils ont été libérés (Resources.UnloadUnusedAssets entre deux parties).
        if (filamentBulb.glass != null || filamentBulbMissing) return filamentBulb;
        filamentBulbMissing = true;
        var prefab = Resources.Load<GameObject>("Art/AmpouleFilament");
        var mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
        var mr = prefab != null ? prefab.GetComponentInChildren<MeshRenderer>() : null;
        if (mf == null || mf.sharedMesh == null || mr == null) return filamentBulb;
        Mesh src = mf.sharedMesh;
        // Sommets dans le repère du modèle (rotation et échelle d'import comprises).
        Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, mf.transform.localRotation, mf.transform.localScale);
        if (mf.transform != prefab.transform) m = Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, Vector3.one) * m;
        Vector3[] v = src.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
        var b = new Bounds(v[0], Vector3.zero);
        foreach (var p in v) b.Encapsulate(p);
        int[] tris = src.triangles;
        var glass = new List<int>();
        var cap = new List<int>();
        float cut = b.min.y + b.size.y * CapFraction;
        for (int t = 0; t < tris.Length; t += 3)
        {
            float cy = (v[tris[t]].y + v[tris[t + 1]].y + v[tris[t + 2]].y) / 3f;
            var into = cy < cut ? cap : glass;
            into.Add(tris[t]); into.Add(tris[t + 1]); into.Add(tris[t + 2]);
        }
        Mesh Part(string name, List<int> idx)
        {
            var mesh = new Mesh { name = name };
            if (v.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.uv = src.uv;
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
        Material glassMat = mr.sharedMaterial;
        Material capMat = GameArt.Lit("CulotAmpoule", Color.white, glassMat != null ? glassMat.mainTexture : null, 0.45f);
        filamentBulb = (Part("VerreAmpoule", glass), Part("CulotAmpoule", cap), glassMat, capMat, b);
        filamentBulbMissing = false;
        return filamentBulb;
    }

    // Tige fine (section carrée 'thick') de a à b.
    static void Beam(MeshBuilder mb, Vector3 a, Vector3 b, float thick)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-8f) return;
        Vector3 f = d.normalized;
        Vector3 r = Vector3.Cross(f, Mathf.Abs(f.y) > 0.9f ? Vector3.forward : Vector3.up).normalized * (thick * 0.5f);
        Vector3 u = Vector3.Cross(r, f).normalized * (thick * 0.5f);
        Vector3[] ring = { r + u, -r + u, -r - u, r - u };
        Vector2 z = Vector2.zero;
        for (int k = 0; k < 4; k++)
        {
            Vector3 p = ring[k], q = ring[(k + 1) % 4];
            mb.Quad(a + p, a + q, b + q, b + p, (p + q).normalized, z, z, z, z);
        }
    }

    // Nombre d'entrées d'une pièce : ouvertures (portes, arches, passages) vers une cellule praticable qui n'est pas à elle.
    static int RoomEntrances(Maze m, Room room)
    {
        int n = 0;
        foreach (var c in room.cells)
            for (int d = 0; d < 4; d++)
            {
                int ni = c.x + DI[d], nj = c.y + DJ[d];
                if (!m.InGrid(ni, nj) || m.RoomAt(ni, nj) == room || HasWall(m, c.x, c.y, d)) continue;
                if (m.Void(ni, nj) && m.Silent(ni, nj)) continue;
                n++;
            }
        return n;
    }

    // ---------- Horloges ----------

    static void TryPlaceClock(StoreyFurnish f, Room room, System.Random rnd)
    {
        if (f.plan.clocks >= MaxClocksPerBlockhaus || rnd.NextDouble() >= ClockChance) return;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            var go = GameArt.SpawnModelFloor("Horloge", f.props, ClockHeight);
            if (go == null) return;
            // Le modèle est très étroit : élargi (comme les horloges de parquet de référence).
            go.transform.localScale = new Vector3(1.55f, 1f, 1.55f);
            var cell = room.cells[rnd.Next(room.cells.Count)];
            var row = PlaceRowAgainstWall(f.m, go, cell, rnd.Next(4), 0f, PlinthRelief + 0.05f, f.placed, rnd, f.y, 1, null);
            if (row == null) { Object.Destroy(go); continue; }
            Physics.SyncTransforms();
            if (!FitInRoom(f.m, room, go) || !FreeSpace(f, WorldBounds(go.transform)) || NearOpening(f.m, room, cell, go.transform.position))
            {
                f.placed.RemoveAt(f.placed.Count - 1);
                Object.Destroy(go);
                continue;
            }
            AddPropCollider(go);
            f.taken.Add(WorldBounds(go.transform));
            DressClock(go, f.m.zone * 10 + f.plan.clocks);
            f.plan.clocks++;
            return;
        }
    }

    // Balancier et aiguilles (19h45) devant le modèle ; l'horloge prend vie (BlockClock).
    static void DressClock(GameObject holder, int id)
    {
        Bounds b = GameArt.LocalBounds(holder.transform);
        // V0.7.26 (Note 04) : le modèle est élargi (échelle non uniforme) ; cadran, aiguilles et balancier en héritaient, aplatis
        // (et cisaillés en tournant). Ils sont posés sur une façade à l'échelle 1 : 'k' convertit le repère du modèle en mètres.
        Vector3 k = holder.transform.localScale;
        var facade = new GameObject("Facade").transform;
        facade.SetParent(holder.transform, false);
        facade.localScale = new Vector3(1f / k.x, 1f / k.y, 1f / k.z);
        Vector3 M(float x, float y, float z) => new Vector3(x * k.x, y * k.y, z * k.z);
        float H = b.size.y, front = b.max.z + 0.012f / k.z;
        Material brass = GameArt.Lit("BalancierGris", new Color(0.62f, 0.62f, 0.6f), null, 0.75f);
        Material black = GameArt.Lit("AiguillesNoires", new Color(0.02f, 0.02f, 0.02f), null, 0.3f);
        // Façade : le modèle Meshy n'a qu'un cadran étiré ; un vrai cadran rond en haut, un coffre vitré sombre dessous.
        float panelW = b.size.x * ClockPanelWidth * k.x;
        Material glass = GameArt.Lit("VitreHorloge", new Color(0.03f, 0.03f, 0.035f), null, 0.92f);
        float gTop = ClockPendulumTop + 0.02f, gLow = ClockGlassBottom;
        var pane = GameArt.Prim(PrimitiveType.Cube, facade, M(b.center.x, b.min.y + H * (gTop + gLow) * 0.5f, front) + Vector3.back * 0.006f,
            new Vector3(panelW, H * k.y * (gTop - gLow), 0.004f), glass);
        pane.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Cadran rond (rayon : la moitié de la façade, sans déborder du haut du coffre).
        Vector3 dial = M(b.center.x, b.min.y + H * ClockDialHeight, front);
        float radius = Mathf.Min(panelW * 0.5f, H * k.y * (1f - ClockDialHeight) * 0.8f);
        var dialGo = GameArt.MeshObject("Cadran", facade, DialMesh(), GameArt.Lit("CadranHorloge", Color.white, DialTexture(), 0.3f));
        dialGo.transform.localPosition = dial + Vector3.back * 0.004f;
        dialGo.transform.localScale = Vector3.one * radius;
        // Balancier : tige et lentille, pendus sous le cadran, devant la vitre du coffre.
        var pivot = new GameObject("Balancier").transform;
        pivot.SetParent(facade, false);
        // V0.7.27 (passe glitchs) : 6 mm devant la vitre (la lentille la traversait, ses faces dans le plan de la vitre).
        pivot.localPosition = M(b.center.x, b.min.y + H * ClockPendulumTop, front) + Vector3.forward * 0.006f;
        float rod = H * k.y * ClockPendulumLength;
        var stick = GameArt.Prim(PrimitiveType.Cube, pivot, Vector3.down * (rod * 0.5f), new Vector3(0.012f, rod, 0.008f), brass);
        var bob = GameArt.Prim(PrimitiveType.Cylinder, pivot, Vector3.down * rod, new Vector3(0.12f, 0.008f, 0.12f), brass);
        bob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        foreach (var g in new[] { stick, bob }) g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Aiguilles : 19h45 (petite aiguille entre le 7 et le 8, grande sur le 9).
        Hand(facade, dial, (7f + 45f / 60f) * 30f, radius * 0.52f, 0.016f, black);
        Hand(facade, dial, 45f * 6f, radius * 0.8f, 0.01f, black);
        var cap = GameArt.Prim(PrimitiveType.Cylinder, facade, dial + Vector3.forward * 0.004f, new Vector3(0.022f, 0.003f, 0.022f), black);
        cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        BlockClock.Attach(holder, id, pivot, facade.TransformPoint(dial));
    }

    // Mesures sur le modèle Horloge (fractions de sa hauteur ; largeur de la façade en fraction de sa largeur) : centre du cadran,
    // haut et longueur du balancier, bas de la vitre.
    const float ClockDialHeight = 0.66f, ClockPendulumTop = 0.565f, ClockPendulumLength = 0.3f, ClockGlassBottom = 0.2f, ClockPanelWidth = 0.6f;

    // Cadran : disque (rayon 1, face vers +Z), coordonnées de texture en cercle.
    static Mesh dialMesh;
    static Mesh DialMesh()
    {
        if (dialMesh != null) return dialMesh;
        const int seg = 32;
        var v = new Vector3[seg + 1];
        var uv = new Vector2[seg + 1];
        var t = new int[seg * 3];
        v[0] = Vector3.zero;
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int k = 0; k < seg; k++)
        {
            float a = k * Mathf.PI * 2f / seg;
            v[k + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            uv[k + 1] = new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
            // Face vers +Z (vue de devant).
            t[k * 3] = 0; t[k * 3 + 1] = k + 1; t[k * 3 + 2] = 1 + (k + 1) % seg;
        }
        dialMesh = new Mesh { name = "CadranHorloge", vertices = v, uv = uv, triangles = t };
        dialMesh.RecalculateNormals();
        dialMesh.RecalculateBounds();
        return dialMesh;
    }

    // Cadran blanc cassé, cerclé de noir, douze graduations (plus épaisses à 12, 3, 6 et 9).
    static Texture2D dialTexture;
    static Texture2D DialTexture()
    {
        if (dialTexture != null) return dialTexture;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "CadranHorloge", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 360f);
                float toTick = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 30f) * 30f));
                bool major = Mathf.RoundToInt(ang / 30f) % 3 == 0;
                bool tick = r > (major ? 0.68f : 0.76f) && r < 0.88f && toTick < (major ? 3.2f : 1.6f);
                bool ring = r > 0.9f;
                byte c = ring || tick ? (byte)18 : (byte)225;
                px[y * size + x] = new Color32(c, c, (byte)Mathf.Max(0, c - 8), 255);
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return dialTexture = tex;
    }

    static void Hand(Transform parent, Vector3 dial, float clockwiseFromTwelve, float length, float width, Material mat)
    {
        var pivot = new GameObject("Aiguille").transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = dial + Vector3.forward * 0.002f;
        // Vue de devant (depuis +Z), +X est à gauche : sens horaire = rotation positive autour de Z.
        pivot.localRotation = Quaternion.Euler(0f, 0f, clockwiseFromTwelve);
        var hand = GameArt.Prim(PrimitiveType.Cube, pivot, Vector3.up * (length * 0.5f), new Vector3(width, length, 0.003f), mat);
        hand.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---------- Vieux téléphones ----------

    static bool PutPhoneOnTop(StoreyFurnish f, GameObject under, System.Random rnd)
    {
        var go = GameArt.SpawnModelFloor("Telephone", f.props, PhoneSize);
        if (go == null) return false;
        Bounds b = WorldBounds(under.transform);
        float topY = under.name.Contains("Armoire") ? b.min.y + b.size.y * WardrobeTopFraction : b.max.y;
        go.transform.SetPositionAndRotation(new Vector3(b.center.x, topY, b.center.z), under.transform.rotation * Quaternion.Euler(0f, Rand(rnd, -25f, 25f), 0f));
        AddPropCollider(go);
        f.plan.phones.Add(go);
        return true;
    }

    // ---------- Cages d'escalier : moquette des paliers, seuils des passages ----------

    static void StairwellFinish(Maze[] storeys, Well w, Kit kit, Transform root, HashSet<Vector2Int> wellCells, System.Func<float, float, float, Vector3> at,
        float halfA, float halfL, float run)
    {
        var carpet = new MeshBuilder();
        void Area(float a0, float l0, float a1, float l1, float y)
        {
            Vector3 p = at(a0, l0, y), q = at(a1, l1, y);
            float x0 = Mathf.Min(p.x, q.x), x1 = Mathf.Max(p.x, q.x), z0 = Mathf.Min(p.z, q.z), z1 = Mathf.Max(p.z, q.z);
            float yy = y + 0.02f;
            carpet.WorldQuad(new Vector3(x0, yy, z0), new Vector3(x1, yy, z0), new Vector3(x1, yy, z1), new Vector3(x0, yy, z1), Vector3.up, 0.25f);
        }
        float bottom = StoreyLevels[0], mid = StoreyLevels[1], high = StoreyLevels[2];
        Area(-halfA, -halfL, halfA, halfL, bottom);
        Area(-halfA, run * 0.5f, halfA, halfL, mid);
        Area(-halfA, -halfL, halfA, -run * 0.5f, high);
        if (!carpet.IsEmpty) GameArt.MeshObject("MoquettePaliers", root, carpet.Build("MoquettePaliers"), CarpetMaterial);
        // Seuils : sous chaque ouverture de la cage vers une cellule voisine, une dalle de l'épaisseur du mur, 5 mm sous le sol (elle ne
        // scintille pas avec lui) : plus de vide entre le palier et la pièce d'à côté.
        for (int s = 0; s < storeys.Length; s++)
        {
            Maze m = storeys[s];
            foreach (var c in w.Cells())
                for (int d = 0; d < 4; d++)
                {
                    var nb = new Vector2Int(c.x + DI[d], c.y + DJ[d]);
                    if (wellCells.Contains(nb) || !m.InGrid(nb.x, nb.y) || m.Void(nb.x, nb.y) || HasWall(m, c.x, c.y, d)) continue;
                    Vector3 dir = new Vector3(DI[d], 0f, DJ[d]);
                    Vector3 center = m.Center(c.x, c.y) + dir * (Cell * 0.5f) + Vector3.up * (StoreyLevels[s] - 0.005f - 0.15f);
                    Vector3 size = d < 2 ? new Vector3(Wall + 0.5f, 0.3f, Cell - Wall) : new Vector3(Cell - Wall, 0.3f, Wall + 0.5f);
                    kit.Box(center, size);
                }
        }
    }
}
