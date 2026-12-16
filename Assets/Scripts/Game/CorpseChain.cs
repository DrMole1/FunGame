using UnityEngine;

// V0.8.8 : La Tête de Cloche qui emporte un cadavre (état Leave, sa cible morte) le tient par une chaîne, depuis sa main libre
// (la gauche : le marteau est dans la droite), reliée à un collier de fer autour du cou du mort. Purement visuel, chez tous les
// joueurs : la chaîne pend entre la main et le collier (sans passer sous le sol) et suit chaque pas.
// Tant que la chaîne le tient, le corps reste couché au sol (CharacterAvatar.CorpseHeld) au lieu de s'enfoncer et de disparaître.
public class CorpseChain : MonoBehaviour
{
    const int MaxLinks = 64, CurveSteps = 24;
    // Maillon : longueur, largeur et épaisseur du fil (m) ; écart entre deux maillons qui s'emboîtent.
    const float LinkLength = 0.11f, LinkWidth = 0.06f, LinkWire = 0.011f, LinkPitch = 0.08f;
    // Collier : épaisseur et jeu autour du cou ; rayon de secours (cou non mesuré) ; plus grand rayon de cou retenu.
    const float CollarThickness = 0.022f, CollarGap = 0.006f, CollarFallback = 0.09f, NeckMaxRadius = 0.3f;
    // Mesure du cou : tranche de mesh retenue de part et d'autre du plan, écart qui sépare deux surfaces (le cou et un bras
    // posé à côté), délai entre deux mesures ; positions essayées, secteurs autour du cou et secteurs vides tolérés.
    const float NeckSlab = 0.015f, SurfaceGap = 0.03f, NeckRemeasure = 1f;
    const int NeckTries = 9, NeckSectors = 16, NeckEmptyMax = 1;
    // Mou de la chaîne : elle est un peu plus longue que l'écart entre la main et le collier.
    const float SlackRatio = 1.08f, SlackMin = 0.3f, GroundLift = 0.012f;

    static Mesh linkMesh, collarMesh;

    TeteDeCloche owner;
    Transform hand;
    Vector3 fallbackHand;
    Transform root, collar;
    readonly Transform[] links = new Transform[MaxLinks];
    readonly Vector3[] curve = new Vector3[CurveSteps + 1];
    readonly float[] lengths = new float[CurveSteps + 1];
    CharacterAvatar held;
    // Collier mesuré sur le corps : position entre la base du cou et la tête (0 à 1, au-delà des deux), rayon (m).
    float collarAlong = 0.5f, collarRadius = CollarFallback, measuredAt = -10f;
    Mesh baked;
    readonly System.Collections.Generic.List<Vector3> bakedVertices = new System.Collections.Generic.List<Vector3>();
    readonly System.Collections.Generic.List<float>[] sectorHits = new System.Collections.Generic.List<float>[NeckSectors];
    readonly System.Collections.Generic.List<float> sectorRadii = new System.Collections.Generic.List<float>();

    // 'leftHand' : l'os de la main libre ; sans squelette, un point fixe du corps (repère de l'entité).
    public void Setup(TeteDeCloche tete, Transform leftHand, Vector3 fallback)
    {
        owner = tete;
        hand = leftHand;
        fallbackHand = fallback;
        root = new GameObject("Chaine").transform;
        root.SetParent(transform, false);
        Material iron = GameArt.Lit("ChaineFer", new Color(0.24f, 0.23f, 0.22f), GameArt.Noise("rust", 64, 0.55f, 0.35f, 23), 0.5f);
        for (int i = 0; i < MaxLinks; i++) links[i] = Part("Maillon", LinkMesh, iron);
        collar = Part("Collier", CollarMesh, iron);
        root.gameObject.SetActive(false);
    }

    Transform Part(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // Le cadavre emporté : la cible de l'entité, morte, tant qu'elle s'éloigne.
    CharacterAvatar Corpse()
    {
        if (owner == null || owner.Current != TeteDeCloche.State.Leave || string.IsNullOrEmpty(owner.TargetId)) return null;
        foreach (var p in PlayerPresence.All)
            if (p != null && p.PlayerId == owner.TargetId) return p.Alive ? null : p.GetComponent<CharacterAvatar>();
        return null;
    }

    void LateUpdate()
    {
        if (root == null) return;
        var corpse = Corpse();
        if (corpse != held)
        {
            Release();
            held = corpse;
            if (held != null) held.CorpseHeld = true;
        }
        Transform neck = held != null ? held.Bone(HumanBodyBones.Neck) : null;
        Transform head = held != null ? held.Bone(HumanBodyBones.Head) : null;
        if (neck == null || head == null || !held.BodyShown)
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
            return;
        }
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

        // Collier : autour du cou, perpendiculaire à lui, à sa taille.
        Vector3 axis = head.position - neck.position;
        if (axis.sqrMagnitude < 1e-6f) axis = head.up;
        if (Time.time - measuredAt >= NeckRemeasure) MeasureNeck(neck.position, head.position);
        collar.localScale = Vector3.one * ((collarRadius + CollarGap + CollarThickness * 0.5f) / CollarMeshRadius);
        Vector3 center = Vector3.LerpUnclamped(neck.position, head.position, collarAlong);
        Vector3 a = hand != null ? hand.position : transform.TransformPoint(fallbackHand);
        Vector3 toHand = Vector3.ProjectOnPlane(a - center, axis);
        if (toHand.sqrMagnitude < 1e-6f) toHand = Vector3.ProjectOnPlane(Vector3.up, axis);
        if (toHand.sqrMagnitude < 1e-6f) toHand = Vector3.Cross(axis, Vector3.right);
        collar.SetPositionAndRotation(center, Quaternion.LookRotation(axis.normalized, toHand.normalized));
        // La chaîne s'accroche à l'anneau du collier, du côté de la main.
        Vector3 b = center + toHand.normalized * (collarRadius + CollarGap + CollarThickness);
        LayChain(a, b);
    }

    // Chaîne pendante (parabole, proche d'une chaînette) entre la main et le collier, posée sur le sol si elle y touche.
    void LayChain(Vector3 a, Vector3 b)
    {
        float span = Vector3.Distance(a, b);
        float length = Mathf.Max(span * SlackRatio, span + SlackMin);
        // Longueur d'une parabole de flèche d : span + 8d²/(3 span).
        float sag = Mathf.Sqrt(Mathf.Max(0f, 3f * span * (length - span) / 8f));
        Vector3 mid = (a + b) * 0.5f;
        float ground = Physics.Raycast(mid + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point.y + GroundLift : float.NegativeInfinity;
        float total = 0f;
        for (int i = 0; i <= CurveSteps; i++)
        {
            float t = i / (float)CurveSteps;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (4f * sag * t * (1f - t));
            if (p.y < ground) p.y = ground;
            curve[i] = p;
            if (i > 0) total += Vector3.Distance(curve[i - 1], p);
            lengths[i] = total;
        }
        int count = Mathf.Min(MaxLinks, Mathf.Max(1, Mathf.RoundToInt(total / LinkPitch)));
        float pitch = total / count;
        int segment = 1;
        Vector3 across = Vector3.Cross(b - a, Vector3.up);
        if (across.sqrMagnitude < 1e-6f) across = Vector3.right;
        for (int i = 0; i < MaxLinks; i++)
        {
            var link = links[i];
            bool used = i < count;
            if (link.gameObject.activeSelf != used) link.gameObject.SetActive(used);
            if (!used) continue;
            float s = (i + 0.5f) * pitch;
            while (segment < CurveSteps && lengths[segment] < s) segment++;
            float k = Mathf.InverseLerp(lengths[segment - 1], lengths[segment], s);
            Vector3 p = Vector3.Lerp(curve[segment - 1], curve[segment], k);
            Vector3 tangent = curve[segment] - curve[segment - 1];
            if (tangent.sqrMagnitude < 1e-8f) tangent = b - a;
            Vector3 side = Vector3.ProjectOnPlane(across, tangent);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.ProjectOnPlane(Vector3.up, tangent);
            // Un maillon sur deux tourné d'un quart de tour : ils s'emboîtent.
            if ((i & 1) == 1) side = Vector3.Cross(tangent, side);
            link.SetPositionAndRotation(p, Quaternion.LookRotation(tangent.normalized, side.normalized));
        }
    }

    // Le cou du mort (les personnages n'ont pas tous la même carrure) : des tranches du corps sont prises le long de l'axe cou-tête.
    // Dans chaque secteur autour de l'axe, la surface la plus proche (le cou et ce qui le recouvre, capuche ou col, mais pas un
    // bras posé plus loin) ; le rayon de la tranche est celui que dépassent un quart des secteurs. Le collier se met sur la
    // tranche la plus fine, fermée tout autour.
    void MeasureNeck(Vector3 neck, Vector3 head)
    {
        measuredAt = Time.time;
        Vector3 axis = head - neck;
        float span = axis.magnitude;
        if (span < 1e-4f) return;
        axis /= span;
        Vector3 u = Vector3.Cross(axis, Vector3.up);
        if (u.sqrMagnitude < 1e-4f) u = Vector3.Cross(axis, Vector3.right);
        u.Normalize();
        Vector3 w = Vector3.Cross(axis, u);
        bakedVertices.Clear();
        foreach (var skin in held.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled || skin.sharedMesh == null) continue;
            if (baked == null) baked = new Mesh { name = "CouMesure" };
            skin.BakeMesh(baked, true);
            var local = baked.vertices;
            var t = skin.transform;
            var m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            foreach (var v in local) bakedVertices.Add(m.MultiplyPoint3x4(v));
        }
        for (int k = 0; k < NeckSectors; k++)
            if (sectorHits[k] == null) sectorHits[k] = new System.Collections.Generic.List<float>();
        float bestRadius = float.MaxValue, bestAlong = 0.5f;
        for (int i = 0; i < NeckTries; i++)
        {
            // Du bas du cou (un peu en dessous de son os) jusqu'au-dessus de la tête.
            float along = Mathf.Lerp(-0.5f, 1.5f, i / (float)(NeckTries - 1));
            Vector3 center = neck + axis * (span * along);
            for (int k = 0; k < NeckSectors; k++) sectorHits[k].Clear();
            foreach (var v in bakedVertices)
            {
                Vector3 d = v - center;
                float height = Vector3.Dot(d, axis);
                if (height < -NeckSlab || height > NeckSlab) continue;
                Vector3 r = d - axis * height;
                float distance = r.magnitude;
                if (distance > NeckMaxRadius) continue;
                float angle = Mathf.Atan2(Vector3.Dot(r, w), Vector3.Dot(r, u));
                sectorHits[Mathf.Clamp((int)((angle + Mathf.PI) / (2f * Mathf.PI) * NeckSectors), 0, NeckSectors - 1)].Add(distance);
            }
            sectorRadii.Clear();
            foreach (var hits in sectorHits)
            {
                if (hits.Count == 0) continue;
                hits.Sort();
                float surface = hits[0];
                for (int k = 1; k < hits.Count && hits[k] - hits[k - 1] <= SurfaceGap; k++) surface = hits[k];
                sectorRadii.Add(surface);
            }
            if (NeckSectors - sectorRadii.Count > NeckEmptyMax) continue;
            sectorRadii.Sort();
            float radius = sectorRadii[Mathf.Min(sectorRadii.Count - 1, Mathf.FloorToInt(sectorRadii.Count * 0.75f))];
            if (radius < bestRadius) { bestRadius = radius; bestAlong = along; }
        }
        if (bestRadius == float.MaxValue) { collarRadius = CollarFallback; collarAlong = 0.5f; return; }
        collarRadius = bestRadius;
        collarAlong = bestAlong;
    }

    void Release()
    {
        if (held != null) held.CorpseHeld = false;
        held = null;
        measuredAt = -10f;
    }

    void OnDisable()
    {
        Release();
        if (root != null) root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        Release();
        if (baked != null) Destroy(baked);
    }

    // ================= Maillages =================

    // Maillon ovale (stade) dans le plan yz, allongé le long de z.
    static Mesh LinkMesh => linkMesh != null ? linkMesh : linkMesh = Ring("Maillon", LinkLength * 0.5f - LinkWire, LinkWidth * 0.5f - LinkWire, LinkWire, 28, 6);

    // Collier : anneau rond dans le plan xy (son axe est z, le long du cou), de rayon moyen CollarMeshRadius, mis à l'échelle du cou.
    const float CollarMeshRadius = 0.1f;
    static Mesh CollarMesh => collarMesh != null ? collarMesh : collarMesh = Ring("Collier", CollarMeshRadius, CollarMeshRadius, CollarThickness * 0.5f, 32, 8, true);

    // Tube fermé autour d'un ovale (demi-longueur 'half', demi-largeur 'radius') ; 'flat' : l'anneau est dans le plan xy.
    static Mesh Ring(string name, float half, float radius, float wire, int around, int sides, bool flat = false)
    {
        var path = new Vector3[around];
        var normals = new Vector3[around];
        for (int i = 0; i < around; i++)
        {
            float angle = i / (float)around * 2f * Mathf.PI;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            // Stade : deux demi-cercles reliés par des côtés droits (cercle si half == radius).
            float straight = Mathf.Max(0f, half - radius);
            Vector2 p = new Vector2(radius * s, radius * c + Mathf.Sign(c) * straight);
            path[i] = flat ? new Vector3(p.x, p.y, 0f) : new Vector3(0f, p.x, p.y);
            normals[i] = flat ? new Vector3(s, c, 0f) : new Vector3(0f, s, c);
        }
        var vertices = new Vector3[around * sides];
        var vertexNormals = new Vector3[around * sides];
        var triangles = new int[around * sides * 6];
        Vector3 planeNormal = flat ? Vector3.forward : Vector3.right;
        for (int i = 0; i < around; i++)
            for (int j = 0; j < sides; j++)
            {
                float angle = j / (float)sides * 2f * Mathf.PI;
                Vector3 n = normals[i] * Mathf.Cos(angle) + planeNormal * Mathf.Sin(angle);
                vertices[i * sides + j] = path[i] + n * wire;
                vertexNormals[i * sides + j] = n;
            }
        int t = 0;
        for (int i = 0; i < around; i++)
            for (int j = 0; j < sides; j++)
            {
                int i2 = (i + 1) % around, j2 = (j + 1) % sides;
                int v00 = i * sides + j, v01 = i * sides + j2, v10 = i2 * sides + j, v11 = i2 * sides + j2;
                triangles[t++] = v00; triangles[t++] = v10; triangles[t++] = v11;
                triangles[t++] = v00; triangles[t++] = v11; triangles[t++] = v01;
            }
        var mesh = new Mesh { name = name, vertices = vertices, normals = vertexNormals, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }
}
