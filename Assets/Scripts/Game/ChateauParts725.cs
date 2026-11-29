using System.Collections.Generic;
using UnityEngine;

// V0.7.25 (11.3) : pièces du Château.
// - CandleArt : bougies (10 modèles Meshy, Resources/Art/Bougie01 à Bougie10), en cire blanche. Les modèles ont une flamme sculptée :
//   repérée une fois par modèle sur le maillage (pointes, puis largeur de la flamme jusqu'à la mèche), elle est recouverte d'une flamme
//   blanche lumineuse, comme un néon. Une petite lumière vacillante (bougie) éclaire faiblement les environs ; pas plus d'une lumière
//   tous les 3 m (les bougies sont nombreuses : le nombre de lampes calculées au pixel reste limité).
// - RedTowerTrap : dernier étage d'une Tour (ou d'un Donjon) rouge : franchir la ligne (le centre de l'étage, vers le mannequin)
//   fait apparaître une Tour temporaire (GameSession).
// - RiggedTarget (EE3) : cible humaine truquée, qui baisse légèrement un bras la première fois qu'un joueur la regarde depuis sa salle.
public static class CandleArt
{
    public const int Models = 10;
    const float FlatDish = 0.0196f;
    const float LightSpacing = 3f, LightRange = 3.2f, LightIntensity = 0.55f;
    // Modèles dont la texture Meshy est sombre : cire blanche à la place.
    static readonly bool[] DarkWax = { true, false, false, false, false, false, true, false, false, true };

    struct Flame { public Vector3 center, size; }   // en fractions de la plus grande dimension du modèle
    static readonly Dictionary<int, List<Flame>> flames = new Dictionary<int, List<Flame>>();
    static readonly List<Vector3> lights = new List<Vector3>();

    // Début du décor d'une zone : les lumières déjà posées ne comptent plus (autre zone).
    public static void BeginZone() => lights.Clear();

    static Material wax;
    // Cire blanche, à peine lumineuse (la lueur de la flamme la traverse).
    static Material Wax
    {
        get
        {
            if (wax != null) return wax;
            wax = GameArt.Emissive("CireBlanche", new Color(0.9f, 0.89f, 0.86f), new Color(0.09f, 0.085f, 0.08f));
            wax.mainTexture = GameArt.Noise("concrete", 64, 0.92f, 0.08f, 5);
            return wax;
        }
    }

    public static Material FlameMaterial(Color tint) =>
        tint == Color.white ? GameArt.Unlit("FlammeBougieBlanche", new Color(1f, 1f, 0.97f)) : GameArt.Unlit("FlammeBougieRouge", new Color(1f, 0.35f, 0.32f));

    // Bougie (modèle 'model', de 0 à 9) posée au sol à l'origine de son parent, sa plus grande dimension à 'size'. 'tint' : couleur
    // de sa lumière (blanc, ou rouge dans une Tour rouge) ; 'allowLight' : peut-elle éclairer (sinon, flamme lumineuse seule).
    public static GameObject Spawn(Transform parent, int model, float size, Color tint, bool allowLight, System.Random rnd)
    {
        string name = "Bougie" + (model + 1).ToString("00");
        var go = GameArt.SpawnModelFloor(name, parent, size);
        if (go == null) return null;
        go.name = "Bougie";
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (DarkWax[model]) r.sharedMaterial = Wax;
        }
        var list = FlamesOf(model, go);
        Material glow = FlameMaterial(tint);
        Renderer first = null;
        Vector3 highest = Vector3.up * size;
        float best = float.NegativeInfinity;
        foreach (var f in list)
        {
            var flame = GameArt.MeshObject("Flamme", go.transform, GameArt.LowSphere, glow);
            flame.transform.localPosition = f.center * size;
            flame.transform.localScale = f.size * size;
            if (first == null) first = flame.GetComponent<Renderer>();
            if (f.center.y > best) { best = f.center.y; highest = f.center * size; }
        }
        if (allowLight && first != null) AddLight(go.transform, highest, tint, first);
        // V0.7.25 (passe glitchs) : la coupelle plate de Bougie07 (2 % de sa taille) scintillait avec le sol ou le dessus d'une caisse :
        // la bougie est enfoncée de son épaisseur (la coupelle passe sous la surface, la bougie reste debout).
        if (model == 6)
            foreach (Transform child in go.transform) child.localPosition += Vector3.down * (size * FlatDish + 0.012f);
        return go;
    }

    // Lumière de la bougie (une seule tous les 'LightSpacing' mètres), vacillante, éteinte pendant le Couvre Feu comme les autres.
    // Appelée une fois la bougie à sa place.
    static void AddLight(Transform candle, Vector3 local, Color tint, Renderer glow)
    {
        var holder = candle.gameObject.AddComponent<CandleLightPending>();
        holder.local = local + Vector3.up * 0.12f;
        holder.tint = tint;
        holder.glow = glow;
    }

    // À appeler après avoir placé la bougie : sa lumière, si aucune autre n'éclaire déjà ce coin.
    public static void Settle(GameObject candle)
    {
        if (candle == null) return;
        var pending = candle.GetComponent<CandleLightPending>();
        if (pending == null) return;
        Vector3 at = candle.transform.TransformPoint(pending.local);
        Object.Destroy(pending);
        foreach (var p in lights) if ((p - at).sqrMagnitude < LightSpacing * LightSpacing) return;
        lights.Add(at);
        var l = new GameObject("LueurBougie").AddComponent<Light>();
        l.transform.SetParent(candle.transform, false);
        l.transform.position = at;
        l.type = LightType.Point;
        l.color = pending.tint == Color.white ? new Color(1f, 0.95f, 0.85f) : new Color(1f, 0.22f, 0.18f);
        l.intensity = LightIntensity;
        l.range = LightRange;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        var flicker = candle.AddComponent<FlickerLight>();
        flicker.Init(l, pending.glow, false);
        flicker.Candle();
    }

    // Flammes d'un modèle (repérées une fois, puis gardées).
    static List<Flame> FlamesOf(int model, GameObject holder)
    {
        if (flames.TryGetValue(model, out var known)) return known;
        var result = new List<Flame>();
        flames[model] = result;
        var pts = new List<Vector3>();
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Matrix4x4 m = holder.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var v = mf.sharedMesh.vertices;
            int step = Mathf.Max(1, v.Length / 6000);
            for (int k = 0; k < v.Length; k += step) pts.Add(m.MultiplyPoint3x4(v[k]));
        }
        if (pts.Count == 0) return result;
        var b = new Bounds(pts[0], Vector3.zero);
        foreach (var p in pts) b.Encapsulate(p);
        float D = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)), H = b.size.y;
        pts.Sort((a, c) => c.y.CompareTo(a.y));
        var tips = new List<Vector3>();
        float r0 = 0.07f * D, band = 0.03f * H;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 p = pts[i];
            if (tips.Count >= 8 || p.y < b.min.y + 0.3f * H) break;
            if (tips.Exists(t => Flat(t - p) < r0)) continue;
            // Une pointe : juste sous elle, la flamme est étroite (un dessus de cire plat s'étale). Points triés par hauteur : on ne
            // regarde que la tranche de hauteur voisine.
            float spread = 0f;
            for (int j = i + 1; j < pts.Count && pts[j].y >= p.y - band; j++)
            {
                float d = Flat(pts[j] - p);
                if (d < 0.15f * D) spread = Mathf.Max(spread, d);
            }
            tips.Add(p);
            if (spread > 0.035f * D) continue;   // (retenue comme sommet, sans flamme)
            result.Add(Measure(pts, i, D, H));
        }
        // Rapportées à la plus grande dimension (la bougie est ensuite posée à la taille voulue).
        for (int k = 0; k < result.Count; k++)
        {
            var f = result[k];
            f.center = new Vector3(f.center.x, f.center.y - b.min.y, f.center.z) / D;
            f.size /= D;
            result[k] = f;
        }
        return result;
    }

    // Profil de la flamme sous sa pointe : elle s'élargit puis se resserre sur la mèche.
    static Flame Measure(List<Vector3> pts, int tipIndex, float D, float H)
    {
        Vector3 tip = pts[tipIndex];
        float step = 0.006f * H, reach = 0.09f * D;
        float maxW = 0f, length = 0.11f * H;
        Vector3 axis = tip;
        bool widened = false;
        // Les points sous la pointe, à sa portée (triés par hauteur décroissante).
        var near = new List<Vector3>();
        for (int j = tipIndex; j < pts.Count && pts[j].y >= tip.y - 40 * step; j++)
            if (Flat(pts[j] - tip) <= reach) near.Add(pts[j]);
        for (int s = 0; s < 40; s++)
        {
            float top = tip.y - s * step, low = top - step;
            float w = 0f;
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var q in near)
            {
                if (q.y > top) continue;
                if (q.y < low) break;
                w = Mathf.Max(w, Flat(q - tip));
                sum += q;
                n++;
            }
            if (n == 0) continue;
            if (w > maxW) { maxW = w; axis = sum / n; widened = s > 1; }
            else if (widened && w < maxW * 0.62f) { length = tip.y - low; break; }
        }
        maxW = Mathf.Clamp(maxW, 0.012f * D, 0.06f * D);
        length = Mathf.Clamp(length, 0.05f * H, 0.25f * H);
        // Un peu plus grande que la flamme sculptée, qu'elle recouvre entièrement.
        return new Flame
        {
            center = new Vector3(axis.x, tip.y - length * 0.5f, axis.z),
            size = new Vector3(maxW * 2.9f, length * 1.25f, maxW * 2.9f),
        };
    }

    static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

    class CandleLightPending : MonoBehaviour
    {
        public Vector3 local;
        public Color tint;
        public Renderer glow;
    }
}

public class RedTowerTrap : MonoBehaviour
{
    public static readonly Dictionary<int, RedTowerTrap> All = new Dictionary<int, RedTowerTrap>();
    public int Id { get; private set; }
    public Vector3 SpawnPoint { get; private set; }
    public float SpawnYaw { get; private set; }
    Vector3 center, toward;
    float radius, floorY;
    bool sent;

    public void Init(int id, Vector3 floorCenter, Vector3 towardMannequin, float floorRadius, Vector3 spawn, float yaw)
    {
        Id = id;
        center = floorCenter;
        toward = new Vector3(towardMannequin.x, 0f, towardMannequin.z).normalized;
        radius = floorRadius;
        floorY = floorCenter.y;
        SpawnPoint = spawn;
        SpawnYaw = yaw;
        All[id] = this;
    }

    void OnDestroy()
    {
        if (All.TryGetValue(Id, out var t) && t == this) All.Remove(Id);
    }

    public void ResetTrap() => sent = false;

    void Update()
    {
        if (sent) return;
        foreach (var p in PlayerPresence.All)
        {
            if (!p.IsLocal || !p.Alive) continue;
            Vector3 pos = p.Position;
            if (pos.y < floorY - 0.6f || pos.y > floorY + 3.5f) continue;
            Vector3 d = pos - center;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            // La ligne : le diamètre de l'étage perpendiculaire à la direction du mannequin.
            if (Vector3.Dot(d, toward) < 0.3f) continue;
            sent = true;
            GameSession.Instance?.TriggerRedTower(this);
            return;
        }
    }
}

// EE3 : cible humaine truquée. Purement local : chez chaque joueur, la première fois qu'il la regarde depuis sa salle, elle baisse
// légèrement un bras, puis ne bouge plus.
public class RiggedTarget : MonoBehaviour
{
    const float LookAngle = 22f, LookRange = 25f, Drop = 14f, DropTime = 0.8f;
    Transform arm;
    Bounds room;
    float t = -1f;

    // 'holder' : la cible (modèle CibleHumaine posé par SpawnModelFloor) ; 'roomBounds' : sa salle (monde).
    public static RiggedTarget Make(GameObject holder, Bounds roomBounds)
    {
        var mf = holder.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return null;
        Mesh src = mf.sharedMesh;
        Matrix4x4 toHolder = holder.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        var v = src.vertices;
        var local = new Vector3[v.Length];
        var b = new Bounds();
        for (int k = 0; k < v.Length; k++)
        {
            local[k] = toHolder.MultiplyPoint3x4(v[k]);
            if (k == 0) b = new Bounds(local[k], Vector3.zero);
            else b.Encapsulate(local[k]);
        }
        float H = b.size.y, cx = b.center.x;
        // Demi-largeur du torse, à hauteur de poitrine (au-dessus des bras tombants) : le 60e centile des écarts au centre.
        var chest = new List<float>();
        foreach (var p in local) if (p.y > b.min.y + 0.66f * H && p.y < b.min.y + 0.74f * H) chest.Add(Mathf.Abs(p.x - cx));
        if (chest.Count < 10) return null;
        chest.Sort();
        float half = chest[(int)(chest.Count * 0.6f)];
        bool Arm(Vector3 p) => p.x - cx > half * 1.08f && p.y > b.min.y + 0.3f * H && p.y < b.min.y + 0.8f * H;
        var tris = src.triangles;
        var bodyTris = new List<int>();
        var armTris = new List<int>();
        for (int k = 0; k < tris.Length; k += 3)
        {
            bool a = Arm(local[tris[k]]) && Arm(local[tris[k + 1]]) && Arm(local[tris[k + 2]]);
            var list = a ? armTris : bodyTris;
            list.Add(tris[k]); list.Add(tris[k + 1]); list.Add(tris[k + 2]);
        }
        if (armTris.Count < 60) return null;
        Mesh Part(List<int> t, string name)
        {
            var m = new Mesh { name = name, indexFormat = src.indexFormat };
            m.vertices = v;
            m.normals = src.normals;
            m.uv = src.uv;
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
        mf.sharedMesh = Part(bodyTris, "CibleCorps");
        // Le bras, sur un pivot à l'épaule (repère de la cible).
        var pivot = new GameObject("BrasTruque").transform;
        pivot.SetParent(holder.transform, false);
        pivot.localPosition = new Vector3(cx + half, b.min.y + 0.74f * H, b.center.z);
        var armGo = new GameObject("Bras");
        armGo.transform.SetParent(pivot, false);
        // Même repère que le maillage d'origine.
        Matrix4x4 m2 = pivot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        armGo.transform.localPosition = m2.GetColumn(3);
        armGo.transform.localRotation = m2.rotation;
        armGo.transform.localScale = m2.lossyScale;
        armGo.AddComponent<MeshFilter>().sharedMesh = Part(armTris, "CibleBras");
        var r = armGo.AddComponent<MeshRenderer>();
        r.sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var rig = holder.AddComponent<RiggedTarget>();
        rig.arm = pivot;
        rig.room = roomBounds;
        return rig;
    }

    void Update()
    {
        if (arm == null) { enabled = false; return; }
        if (t >= 0f)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / DropTime));
            arm.localRotation = Quaternion.AngleAxis(-Drop * k, Vector3.forward);
            if (t >= DropTime) enabled = false;
            return;
        }
        Camera cam = Camera.main;
        if (cam == null) return;
        PlayerPresence me = null;
        foreach (var p in PlayerPresence.All) if (p.IsLocal) me = p;
        if (me == null || !me.Alive || !room.Contains(me.Position + Vector3.up * 0.5f)) return;
        Vector3 target = arm.position;
        Vector3 to = target - cam.transform.position;
        if (to.magnitude > LookRange || Vector3.Angle(cam.transform.forward, to) > LookAngle) return;
        // En vision directe : rien entre la caméra et la cible (hors elle-même).
        if (Physics.Linecast(cam.transform.position, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform)) return;
        t = 0f;
    }
}
