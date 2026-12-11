using UnityEngine;
using UnityEngine.UI;

// Le chien du secret (17.7, V0.7.32) : le modèle du Perso 9, debout, la tête levée vers la caméra ; puis le texte rouge sang.
public class SecretDog : MonoBehaviour
{
    const float Height = 1.8f;

    // V0.7.33 (19, Note 02) : un os de tête ajouté au maillage (modèle sans squelette) : tout ce qui est au-dessus du cou le suit,
    // avec une transition douce au niveau du cou. Hauteurs en fraction de la taille du chien (pieds à 0, tête à Height).
    const float NeckLow = 0.755f, NeckHigh = 0.817f, NeckPivotY = 0.8f, NeckPivotZ = -0.05f;
    // Au repos, le modèle lève la tête : son regard monte d'environ 37° au-dessus de l'horizontale. Ses yeux sont un peu au-dessus
    // et en avant du pivot du cou.
    const float RestGazeUp = 37f;
    static readonly Vector3 EyesFromPivot = new Vector3(0f, 0.16f, 0.1f);

    public static GameObject Create(Vector3 pos, float yaw, Vector3? lookAt = null)
    {
        var go = new GameObject("ChienSecret");
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var prefab = Resources.Load<GameObject>("SecretDog");
        if (prefab == null) return go;
        var m = Instantiate(prefab, go.transform);
        Bounds b = GameArt.LocalBounds(go.transform);
        m.transform.localScale *= Height / Mathf.Max(0.01f, b.size.y);
        b = GameArt.LocalBounds(go.transform);
        m.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        SelfLit(go.transform);
        Transform head = AddHeadBone(go.transform);
        if (head != null && lookAt.HasValue) LookAt(go.transform, head, lookAt.Value);
        return go;
    }

    // V0.8 (Note 03) : le chien se voit même dans l'obscurité, et distinctement à travers la caméra de la Control Room : sa propre
    // texture lui sert d'émission (il paraît éclairé, sans briller). Même variante du shader Standard que les matériaux émissifs
    // du jeu (_EMISSION seul) : présente dans le build.
    static readonly Color SelfLight = new Color(0.55f, 0.55f, 0.55f);

    static void SelfLit(Transform root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                var m = new Material(mats[i]) { name = mats[i].name + " (eclaire)" };
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", m.mainTexture);
                m.SetColor("_EmissionColor", SelfLight * m.color);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    // Remplace chaque MeshRenderer du modèle par un SkinnedMeshRenderer à deux os : le corps (la racine) et la tête.
    static Transform AddHeadBone(Transform root)
    {
        var head = new GameObject("Tete").transform;
        head.SetParent(root, false);
        head.localPosition = new Vector3(0f, NeckPivotY * Height, NeckPivotZ);
        bool any = false;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            Mesh src = mf.sharedMesh;
            if (mr == null || src == null || !src.isReadable) continue;
            var mesh = Instantiate(src);
            mesh.name = src.name + " (tete)";
            Vector3[] v = mesh.vertices;
            var weights = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float y = root.InverseTransformPoint(mf.transform.TransformPoint(v[i])).y / Height;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NeckLow, NeckHigh, y));
                weights[i] = new BoneWeight { boneIndex0 = 1, weight0 = w, boneIndex1 = 0, weight1 = 1f - w };
            }
            mesh.boneWeights = weights;
            var skin = new GameObject("Peau").transform;
            skin.SetParent(mf.transform, false);
            mesh.bindposes = new[] { root.worldToLocalMatrix * skin.localToWorldMatrix, head.worldToLocalMatrix * skin.localToWorldMatrix };
            var smr = skin.gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.sharedMaterials = mr.sharedMaterials;
            smr.bones = new[] { root, head };
            smr.rootBone = root;
            smr.shadowCastingMode = mr.shadowCastingMode;
            smr.receiveShadows = mr.receiveShadows;
            // Marge pour la tête inclinée (les limites ne sont pas recalculées).
            Bounds lb = mesh.bounds;
            lb.Expand(0.6f);
            smr.localBounds = lb;
            mr.enabled = false;
            any = true;
        }
        if (!any) { Destroy(head.gameObject); return null; }
        return head;
    }

    // Incline la tête (vers le haut ou le bas) pour que les yeux fixent le point donné.
    static void LookAt(Transform root, Transform head, Vector3 target)
    {
        Vector3 local = root.InverseTransformPoint(target);
        // Yeux une fois la tête inclinée : on affine en deux passes (ils bougent un peu avec l'inclinaison).
        float pitch = 0f;
        for (int k = 0; k < 2; k++)
        {
            Vector3 eyes = head.localPosition + Quaternion.Euler(pitch, 0f, 0f) * EyesFromPivot;
            Vector3 d = local - eyes;
            float down = Mathf.Atan2(-d.y, Mathf.Max(0.05f, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(RestGazeUp + down, -10f, 85f);
        }
        head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // V0.7.34 (Note 02) : plus de texte écrit, une image au mur (Texte_Piotr_xx, la langue du joueur au moment où elle apparaît),
    // l'écriture rouge seule, sans son fond noir (Resources/Art/Decor/TextePiotr_xx). Même largeur que l'ancien texte.
    public const float TextWidth = 1.6f;

    public static GameObject CreateText(Vector3 pos, float yaw)
    {
        var go = new GameObject("TexteSecret");
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        string code = Loc.Current == Lang.Fr ? "FR" : Loc.Current == Lang.Es ? "ES" : Loc.Current == Lang.Ru ? "RU" : "EN";
        var image = Resources.Load<Texture2D>("Art/Decor/TextePiotr_" + code);
        if (image == null || image.width <= 0) return go;
        var mat = new Material(Shader.Find("Sprites/Default")) { name = "TextePiotr_" + code, mainTexture = image };
        var quad = GameArt.Prim(PrimitiveType.Quad, go.transform, Vector3.zero, new Vector3(TextWidth, TextWidth / ImageAspects.Of(image), 1f), mat);
        quad.name = "Manuscrit";
        quad.transform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}

// Écran du joueur brouillé (neige de télévision).
public class CameraStatic : MonoBehaviour
{
    float until;
    RawImage image;

    public static void Play(float seconds)
    {
        var go = new GameObject("CameraBrouillee");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var child = new GameObject("Neige");
        child.transform.SetParent(go.transform, false);
        var s = go.AddComponent<CameraStatic>();
        s.image = child.AddComponent<RawImage>();
        s.image.raycastTarget = false;
        s.image.color = new Color(1f, 1f, 1f, 0.75f);
        var rt = s.image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        s.image.texture = ControlScreen.Snow;
        s.until = Time.time + seconds;
        GameAudio.Play2D("tv_static", 0.5f);
    }

    void Update()
    {
        if (Time.time >= until) { Destroy(gameObject); return; }
        image.uvRect = new Rect(Random.value, Random.value, 2f, 2f);
    }
}

// Portrait de Pavlov (19, Note 02) : 2 s après la porte du Bureau L.I.V. poussée, il tombe et finit adossé au mur, au sol.
public class FallingPortrait : MonoBehaviour
{
    public static FallingPortrait Current { get; private set; }
    const float Delay = 2f, Gravity = 9.81f, Lean = 14f;
    // V0.8.5 (Note 05) : il tombe 50 % plus vite (chute 1,5 fois plus courte ; le délai de 2 s ne change pas).
    const float FallSpeed = 1.5f;
    Vector3 restPos, fallenPos;
    Quaternion restRot, fallenRot;
    float timer = -1f;
    bool landed;

    public static void Attach(Transform pivot, bool fallen)
    {
        if (pivot == null) return;
        var f = pivot.gameObject.AddComponent<FallingPortrait>();
        f.restPos = pivot.localPosition;
        f.restRot = pivot.localRotation;
        Vector3 inward = pivot.forward;
        Vector3 local = pivot.parent != null ? pivot.parent.InverseTransformDirection(inward) : inward;
        Bounds b = GameArt.LocalBounds(pivot);
        Quaternion flat = Quaternion.LookRotation(local, Vector3.up);
        f.fallenRot = flat * Quaternion.Euler(-Lean, 0f, 0f);
        float half = b.extents.y;
        // Le bas écarté du mur, le haut appuyé contre lui.
        f.fallenPos = new Vector3(f.restPos.x, half * Mathf.Cos(Lean * Mathf.Deg2Rad) + 0.02f, f.restPos.z) + local * (half * Mathf.Sin(Lean * Mathf.Deg2Rad) + 0.02f);
        Current = f;
        f.Set(fallen, false);
    }

    public void Set(bool fallen, bool animate)
    {
        timer = fallen && animate ? 0f : -1f;
        landed = fallen && !animate;
        transform.localPosition = landed ? fallenPos : restPos;
        transform.localRotation = landed ? fallenRot : restRot;
    }

    void Update()
    {
        if (timer < 0f || landed) return;
        timer += Time.deltaTime;
        float t = (timer - Delay) * FallSpeed;
        if (t < 0f) return;
        float drop = restPos.y - fallenPos.y, k = Mathf.Clamp01(0.5f * Gravity * t * t / Mathf.Max(0.01f, drop));
        transform.localPosition = Vector3.Lerp(restPos, fallenPos, k);
        transform.localRotation = Quaternion.Slerp(restRot, fallenRot, k);
        if (k < 1f) return;
        landed = true;
        // V0.7.33 (19, Note 01) : Simple_Hit, et aucun autre son.
        GameAudio.Play3D("simple_hit", transform.position, 1f, 20f, 0.05f);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
