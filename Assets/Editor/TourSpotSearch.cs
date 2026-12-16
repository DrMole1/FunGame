using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : cherche, dans l'Échiquier des zones 1 à 5 de la partie en cours, de quoi filmer
// La Tour qui marche en ligne droite (TourShot) :
// - un trajet (élan compris) où rien n'est à moins de 'Clearance' m de son corps : ni décor (pièces d'échecs, colonnes, lampes,
//   yeux, caisses, plateformes, rampes...), ni marche ou rebord ; les murs ne comptent pas ;
// - pour chacun des trois plans, une caméra à 'CamDistance' m derrière elle (de dos ; en plongée ; en contre-plongée) d'où on la
//   voit vraiment : la part visible de la Tour est mesurée au rendu (avec et sans elle), car certains décors (toboggans) n'ont pas
//   de collision sur la ligne de vue.
public static class TourSpotSearch
{
    public static float Clearance = 6f, BodyHeight = 3.6f, CamDistance = 26.4f, MinVisible = 0.6f, PreRoll = 1.4f;
    public static Vector3 Start, Dir;
    public static Vector3[] Cams;
    public static bool Found;

    const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
    const int TourLayer = 31;

    public static string Run()
    {
        Found = false;
        var s = Object.FindObjectOfType<GameSession>();
        if (s == null || s.Teleport("1") == null) return "partie pas prête";
        var env = typeof(GameSession).GetMethod("EnvironmentAt", Priv);
        var report = new StringBuilder();
        float bestScore = -1f;
        string best = "";
        Tour probe = Entity.Create<Tour>(null, 951, Vector3.zero, 0f, null);
        // Le petit décor loin de la caméra principale est éteint (WorldStreamer.CullFarDecor) : rallumé le temps de la
        // recherche, sinon les caméras d'essai le traversent sans le voir.
        var culled = new List<Renderer>();
        foreach (var r in Object.FindObjectsOfType<Renderer>()) if (r.forceRenderingOff) { culled.Add(r); r.forceRenderingOff = false; }
        foreach (var t in probe.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = TourLayer;
        try
        {
            for (int zone = 1; zone <= 5; zone++)
            {
                s.Teleport(zone.ToString());
                var zones = (System.Collections.IList)typeof(GameSession).GetField("zones", Priv).GetValue(s);
                var zr = (WorldBuilder.ZoneRefs)zones[zone - 1];
                // Zone loin du joueur : le jeu ne la dessine plus (UpdateZoneVisibility, à l'image suivante seulement).
                zr.ShowVisuals();
                zr.lastNeeded = Time.unscaledTime;
                foreach (var r in zr.root.GetComponentsInChildren<Renderer>()) if (r.forceRenderingOff) { culled.Add(r); r.forceRenderingOff = false; }
                var clear = BuildClearance(s, env, zr, out Bounds area, out camClear);
                int corridors = 0;
                float speed = TourShot.Speed;
                for (float x = area.min.x + 3; x < area.max.x - 3; x += 2f)
                    for (float z = area.min.z + 3; z < area.max.z - 3; z += 2f)
                    {
                        var st = new Vector3(x, 0f, z);
                        if (!clear(st)) continue;
                        for (int a = 0; a < 360; a += 45)
                        {
                            Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                            bool ok = true;
                            for (float t = -PreRoll; t <= 3.05f && ok; t += 0.4f) ok = clear(st + d * speed * t);
                            if (!ok) continue;
                            corridors++;
                            float score = ChooseCameras(probe, st, d, out var cams, out string angles);
                            if (score <= bestScore) continue;
                            bestScore = score;
                            Found = true;
                            Start = st;
                            Dir = d;
                            Cams = cams;
                            best = "Zone " + zone + " : départ " + st.ToString("F0") + " cap " + a + " ; angles " + angles + " ; note " + score.ToString("F1");
                        }
                    }
                report.Append("zone " + zone + " : " + corridors + " couloirs\n");
            }
        }
        finally
        {
            Object.Destroy(probe.gameObject);
            foreach (var r in culled) if (r != null) r.forceRenderingOff = true;
        }
        return report.ToString() + (Found ? best : "rien");
    }

    static System.Func<Vector3, bool> camClear;

    // Hauteur de la caméra de chaque plan : de dos à hauteur d'homme, légère plongée, contre-plongée.
    public static float[] Heights = { 2f, 4f, 0.5f };

    // Caméra du plan i (hauteur : Heights), à CamDistance derrière la Tour sous l'angle 'ang'.
    static bool CameraAt(Tour probe, Vector3 st, Vector3 d, int i, float ang, out Vector3 p)
    {
        float speed = TourShot.Speed;
        Vector3 basep = st + d * speed * (i + 0.5f) + (Quaternion.Euler(0, ang, 0) * -d) * CamDistance;
        float ceil = Physics.Raycast(basep + Vector3.up * 0.5f, Vector3.up, out var ch, 40f, ~0, QueryTriggerInteraction.Ignore) ? ch.distance + 0.5f : 40f;
        float h = Heights[i];
        p = basep + Vector3.up * h;
        if (ceil < h + 1f) return false;
        if (Physics.CheckSphere(p, 0.4f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (!Physics.Raycast(p, Vector3.down, 15f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (!camClear(p)) return false;   // décor sans collision (blocs fusionnés) collé à l'objectif
        foreach (float tt in new[] { i + 0.05f, i + 0.5f, i + 0.95f })
            if (Visible(probe, st + d * speed * tt, d, p) < MinVisible) return false;
        return true;
    }

    // Choisit une caméra par plan, les trois sous des angles aussi différents que possible (au moins 20° l'un de l'autre),
    // le premier plan le plus franchement de dos. Renvoie une note (plus haut = mieux ; négatif = impossible).
    static float ChooseCameras(Tour probe, Vector3 st, Vector3 d, out Vector3[] cams, out string angles)
    {
        cams = null;
        angles = "";
        var ok = new List<float>[3];
        var pos = new Dictionary<float, Vector3>[3];
        for (int i = 0; i < 3; i++)
        {
            ok[i] = new List<float>();
            pos[i] = new Dictionary<float, Vector3>();
            for (float ang = -60f; ang <= 60f; ang += 10f)
                if (CameraAt(probe, st, d, i, ang, out var p)) { ok[i].Add(ang); pos[i][ang] = p; }
            if (ok[i].Count == 0) return -1f;
        }
        float best = -1f;
        foreach (float a0 in ok[0])
            foreach (float a1 in ok[1])
                foreach (float a2 in ok[2])
                {
                    float sc = Mathf.Min(Mathf.Abs(a0 - a1), 20f) + Mathf.Min(Mathf.Abs(a1 - a2), 20f) + Mathf.Min(Mathf.Abs(a0 - a2), 20f) - 0.1f * Mathf.Abs(a0);
                    if (sc <= best) continue;
                    best = sc;
                    cams = new[] { pos[0][a0], pos[1][a1], pos[2][a2] };
                    angles = a0 + "° " + a1 + "° " + a2 + "°";
                }
        return best;
    }

    static RenderTexture rt;
    static Texture2D tex;

    // Part de la Tour (posée en 'at') visible depuis 'camPos' : pixels où elle change l'image, sur ceux qu'elle couvre seule.
    public static float Visible(Tour probe, Vector3 at, Vector3 d, Vector3 camPos)
    {
        var cam = Camera.main;
        if (rt == null) { rt = new RenderTexture(320, 180, 24); tex = new Texture2D(320, 180, TextureFormat.RGB24, false); }
        probe.transform.SetPositionAndRotation(at, Quaternion.LookRotation(d));
        Vector3 pos0 = cam.transform.position; Quaternion rot0 = cam.transform.rotation;
        int mask = cam.cullingMask; float fov = cam.fieldOfView; var flags = cam.clearFlags; var bg = cam.backgroundColor;
        float fog0 = RenderSettings.fogDensity;
        RenderSettings.fogDensity = fog0 * TourShot.FogScale;
        cam.transform.position = camPos;
        cam.transform.LookAt(at + Vector3.up * 2.1f);
        cam.fieldOfView = 46f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        var only = Grab(cam, 1 << TourLayer);
        cam.clearFlags = flags;
        cam.backgroundColor = bg;
        var with = Grab(cam, mask | (1 << TourLayer));
        var without = Grab(cam, mask & ~(1 << TourLayer));
        cam.cullingMask = mask; cam.fieldOfView = fov;
        RenderSettings.fogDensity = fog0;
        cam.transform.SetPositionAndRotation(pos0, rot0);
        int total = 0, shown = 0;
        for (int k = 0; k < only.Length; k++)
        {
            var c = only[k];
            if (c.r + c.g + c.b <= 6) continue;
            total++;
            var a = with[k]; var b = without[k];
            if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 6) shown++;
        }
        return total < 20 ? 0f : (float)shown / total;
    }

    static Color32[] Grab(Camera cam, int mask)
    {
        cam.cullingMask = mask;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        return tex.GetPixels32();
    }

    // Vrai si le point (au sol, dans l'Échiquier) a 'Clearance' m dégagés autour du corps de la Tour (décor et reliefs ; murs exclus).
    static System.Func<Vector3, bool> BuildClearance(GameSession s, MethodInfo env, WorldBuilder.ZoneRefs zr, out Bounds area, out System.Func<Vector3, bool> cameraClear)
    {
        Transform root = zr.root.transform;
        area = new Bounds();
        bool init = false;
        foreach (Transform c in root)
            if (c.name.EndsWith("_Sol") && c.TryGetComponent<Renderer>(out var rr))
            {
                if (!init) { area = rr.bounds; init = true; }
                else area.Encapsulate(rr.bounds);
            }
        var boxes = new List<Bounds>();
        var hash = new Dictionary<long, List<Vector3>>();
        foreach (Transform g in root)
        {
            string n = g.name;
            if (n.Contains("_Bloc_") || n.Contains("_Murs_") || n == "Colliders" || n.StartsWith("Reflets")) continue;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                Mesh m = mf != null ? mf.sharedMesh : null;
                if (m != null && m.isReadable && r.bounds.size.magnitude > 3f)
                {
                    var v = m.vertices;
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 p = r.transform.TransformPoint(v[i]);
                        long k = Key(Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.y / 2f), Mathf.FloorToInt(p.z / 2f));
                        if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<Vector3>();
                        l.Add(p);
                    }
                }
                else boxes.Add(r.bounds);
            }
        }
        cameraClear = c =>
        {
            foreach (var bx in boxes) if ((bx.ClosestPoint(c) - c).sqrMagnitude < 1f) return false;
            int x0 = Mathf.FloorToInt(c.x / 2f), y0 = Mathf.FloorToInt(c.y / 2f), z0 = Mathf.FloorToInt(c.z / 2f);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                        if (hash.TryGetValue(Key(x0 + i, y0 + j, z0 + k), out var l))
                            foreach (var q in l) if ((q - c).sqrMagnitude < 2.25f) return false;
            return true;
        };
        var cache = new Dictionary<long, bool>();
        float need = Clearance, H = BodyHeight;
        return a0 =>
        {
            long ck = Key(Mathf.RoundToInt(a0.x * 2f), 0, Mathf.RoundToInt(a0.z * 2f));
            if (cache.TryGetValue(ck, out var cv)) return cv;
            bool ok = false;
            if (Physics.Raycast(new Vector3(a0.x, 1.5f, a0.z), Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y) < 0.05f && hit.normal.y > 0.95f && hit.collider.transform.IsChildOf(zr.structure)
                && (TerrainKind)env.Invoke(s, new object[] { hit.point }) == TerrainKind.Echiquier)
            {
                Vector3 a = hit.point;
                ok = true;
                float Dist(Vector3 q) => Vector3.Distance(new Vector3(a.x, Mathf.Clamp(q.y, a.y, a.y + H), a.z), q);
                foreach (var bx in boxes)
                {
                    if ((bx.center - a).sqrMagnitude > 1600f) continue;
                    if (Dist(bx.ClosestPoint(new Vector3(a.x, Mathf.Clamp(bx.center.y, a.y, a.y + H), a.z))) < need) { ok = false; break; }
                }
                int cx = Mathf.FloorToInt(a.x / 2f), cy = Mathf.FloorToInt(a.y / 2f), cz = Mathf.FloorToInt(a.z / 2f);
                for (int i = -4; i <= 4 && ok; i++)
                    for (int j = -4; j <= 6 && ok; j++)
                        for (int k = -4; k <= 4 && ok; k++)
                            if (hash.TryGetValue(Key(cx + i, cy + j, cz + k), out var l))
                                foreach (var q in l) if (Dist(q) < need) { ok = false; break; }
                if (ok)
                    foreach (var c in Physics.OverlapCapsule(a + Vector3.up * 0.2f, a + Vector3.up * H, need, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Entity>() != null) continue;
                        Bounds cb = c.bounds;
                        if (cb.size.y >= 3.5f && Mathf.Min(cb.size.x, cb.size.z) < 1.5f) continue;   // mur
                        for (float h = 0.1f; h <= H && ok; h += 0.4f)
                        {
                            Vector3 q = a + Vector3.up * h;
                            Vector3 cp = c is MeshCollider mc && !mc.convex ? cb.ClosestPoint(q) : c.ClosestPoint(q);
                            if (cp.y >= 0.06f && Vector3.Distance(cp, q) < need) ok = false;
                        }
                        if (!ok) break;
                    }
            }
            cache[ck] = ok;
            return ok;
        };
    }

    static long Key(int x, int y, int z) => ((long)(x + 5000) * 10000 + (y + 5000)) * 10000 + (z + 5000);
}
