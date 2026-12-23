using UnityEngine;

// Rasput (GDD 4, V0.3.3) : un clown à ressort dans une grande boîte, dans le Hub. Cliquer sur la boîte l'ouvre (Bouton Rouge
// enclenché) ; Rasput fixe alors le joueur le plus proche. Il achète l'objet sélectionné et sourit 3 s ;
// cliqué les mains vides, il se met en colère, et recommencer pendant sa colère lui vaut un coup de tête mortel.
// L'hôte décide de son état (GameSession) ; chaque client l'anime ici.
public class Rasput : Interactable, IKillFace
{
    public enum Mood { Closed = 0, Open = 1, Angry = 2 }

    const float BoxHeight = 1.95f, BustHeight = 2.0f;
    // Pivot de la tête (base du cou) au ras de la boîte ouverte ; le bas du modèle (ressort) reste dans la boîte.
    const float NeckY = BoxHeight + 0.2f, NeckFraction = 0.42f;
    // Le buste remonte de 'Rise' quand la boîte s'ouvre ; fermé, il est caché sous le couvercle.
    const float Rise = 1.5f;
    const float LookRange = 14f;

    public Mood State { get; private set; }

    // Chaque joueur tué par Rasput laisse une empreinte de plus sur le couvercle. Emplacements libres sur l'image du couvercle
    // (1024 x 1024, colonne, ligne) et rotation en degrés ; au-delà du dernier, le couvercle ne change plus.
    static readonly Vector3[] PrintSpots =
    {
        new Vector3(150f, 330f, 15f), new Vector3(880f, 570f, -25f), new Vector3(130f, 690f, 40f), new Vector3(850f, 760f, -10f),
        new Vector3(430f, 890f, 170f), new Vector3(190f, 190f, -35f), new Vector3(800f, 215f, 30f), new Vector3(590f, 690f, 200f),
    };
    const float PrintWidth = 0.19f, PrintAspect = 238f / 180f, ImageSize = 1024f;
    static Material printMaterial;
    readonly System.Collections.Generic.List<GameObject> prints = new System.Collections.Generic.List<GameObject>();
    public int Kills { get; private set; }
    float width, lidSize, lidTop;

    Transform lid, bust, head;
    GameObject abyss;
    GameObject angryEyes;
    Light angryLight;
    float rise, riseVelocity, lidAngle;
    float smileUntil, attackTime = -10f;
    Vector3 attackDir;
    float yaw, pitch;

    public static Rasput Create(Transform anchor)
    {
        var go = new GameObject("Rasput");
        go.transform.SetParent(anchor, false);
        var rasput = go.AddComponent<Rasput>();

        // Boîte (ouverte sur le dessus) et couvercle articulé sur son bord arrière.
        var box = GameArt.SpawnModel("RasputBox", go.transform, BoxHeight);
        float width = 1.5f;
        if (box == null)
        {
            Material red = GameArt.Lit("RasputBoxRed", new Color(0.45f, 0.06f, 0.07f), null, 0.3f);
            Material blue = GameArt.Lit("RasputBoxBlue", new Color(0.12f, 0.22f, 0.45f), null, 0.3f);
            float t = 0.08f;
            GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, t * 0.5f, 0f), new Vector3(width, t, width), red);
            GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, BoxHeight * 0.5f, width * 0.5f), new Vector3(width, BoxHeight, t), blue);
            GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, BoxHeight * 0.5f, -width * 0.5f), new Vector3(width, BoxHeight, t), red);
            GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(width * 0.5f, BoxHeight * 0.5f, 0f), new Vector3(t, BoxHeight, width), red);
            GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(-width * 0.5f, BoxHeight * 0.5f, 0f), new Vector3(t, BoxHeight, width), red);
        }
        else width = Mathf.Max(GameArt.LocalBounds(box.transform).size.x, GameArt.LocalBounds(box.transform).size.z);

        rasput.lid = new GameObject("Charniere").transform;
        rasput.lid.SetParent(go.transform, false);
        rasput.lid.localPosition = new Vector3(0f, BoxHeight, -width * 0.5f);
        // Ajout V0.6.2 : couvercle Meshy (étoile, empreintes de pattes ensanglantées), posé à plat, le haut du dessin côté charnière.
        float lidSize = width * 1.04f;
        rasput.width = width;
        rasput.lidSize = lidSize;
        rasput.lidTop = 0.112f;
        var lidModel = GameArt.SpawnModel("RasputCouvercle", rasput.lid, lidSize);
        if (lidModel != null)
        {
            float thickness = GameArt.LocalBounds(lidModel.transform).size.z;
            rasput.lidTop = thickness * 0.93f;
            lidModel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            lidModel.transform.localPosition = new Vector3(0f, thickness * 0.5f, (width + lidSize) * 0.5f);
        }
        else
        {
            var lidMat = GameArt.Lit("RasputLid", new Color(0.4f, 0.07f, 0.08f), null, 0.35f);
            GameArt.Prim(PrimitiveType.Cube, rasput.lid, new Vector3(0f, 0.04f, width * 0.5f), new Vector3(lidSize, 0.08f, lidSize), lidMat);
            GameArt.Prim(PrimitiveType.Cube, rasput.lid, new Vector3(0f, 0.09f, width * 0.5f), new Vector3(width * 0.8f, 0.03f, width * 0.8f),
                GameArt.Lit("RasputGold", new Color(0.75f, 0.58f, 0.2f), null, 0.6f));
            foreach (var c in rasput.lid.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        // V0.4.1 : boîte ouverte, une surface noire sous le rebord cache le bas du ressort et le fond de la boîte.
        rasput.abyss = GameArt.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, BoxHeight - 0.06f, 0f),
            new Vector3(width * 0.76f, 0.01f, width * 0.76f), GameArt.Unlit("RasputAbyss", new Color(0.005f, 0.005f, 0.008f)));
        Destroy(rasput.abyss.GetComponent<Collider>());
        rasput.abyss.SetActive(false);

        // Buste du clown : pivot à la base du cou pour regarder les joueurs.
        rasput.bust = new GameObject("Buste").transform;
        rasput.bust.SetParent(go.transform, false);
        rasput.head = new GameObject("Tete").transform;
        rasput.head.SetParent(rasput.bust, false);
        rasput.head.localPosition = new Vector3(0f, NeckY, 0f);
        var model = GameArt.SpawnModel("Rasput", rasput.head, BustHeight);
        if (model != null) model.transform.localPosition = new Vector3(0f, -BustHeight * NeckFraction, 0f);
        else
        {
            GameArt.Prim(PrimitiveType.Sphere, rasput.head, new Vector3(0f, 0.55f, 0f), Vector3.one * 0.55f, GameArt.Lit("RasputFace", new Color(0.92f, 0.88f, 0.82f)));
            GameArt.Prim(PrimitiveType.Cylinder, rasput.head, new Vector3(0f, 0.2f, 0f), new Vector3(0.8f, 0.06f, 0.8f), GameArt.Lit("RasputCollar", new Color(0.9f, 0.88f, 0.8f)));
        }

        // Yeux rouges de colère, posés devant les yeux peints du visage.
        rasput.angryEyes = new GameObject("Yeux");
        rasput.angryEyes.transform.SetParent(rasput.head, false);
        var eyeMat = GameArt.Emissive("RasputAngryEye", new Color(1f, 0.1f, 0.05f), new Color(1f, 0.05f, 0f) * 2.5f);
        foreach (float x in new[] { -EyeSpacing, EyeSpacing })
        {
            var eye = GameArt.Prim(PrimitiveType.Sphere, rasput.angryEyes.transform, new Vector3(x, EyeHeight, EyeDepth), new Vector3(0.09f, 0.065f, 0.04f), eyeMat);
            Destroy(eye.GetComponent<Collider>());
        }
        rasput.angryLight = new GameObject("Colere").AddComponent<Light>();
        rasput.angryLight.transform.SetParent(rasput.head, false);
        rasput.angryLight.transform.localPosition = new Vector3(0f, EyeHeight, 0.4f);
        rasput.angryLight.type = LightType.Point;
        rasput.angryLight.color = new Color(1f, 0.15f, 0.05f);
        rasput.angryLight.range = 3.5f;
        rasput.angryLight.intensity = 2f;
        rasput.angryLight.shadows = LightShadows.None;
        rasput.angryEyes.SetActive(false);
        rasput.angryLight.enabled = false;

        rasput.rise = -Rise;
        rasput.bust.localPosition = new Vector3(0f, rasput.rise, 0f);
        // Sélection : toute la boîte (et le clown quand il en sort).
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, BoxHeight * 0.75f, 0f);
        col.size = new Vector3(width * 1.1f, BoxHeight * 1.5f, width * 1.1f);
        var solid = go.AddComponent<BoxCollider>();
        solid.center = new Vector3(0f, BoxHeight * 0.5f, 0f);
        solid.size = new Vector3(width, BoxHeight, width);
        return rasput;
    }

    // V0.8 (17.3) : Rasput du Hub 0. Boîte ouverte, couvercle relevé, Rasput sorti, immobile, légèrement penché sur sa gauche ; plus un
    // objet interactif (ni contour, ni texte, ni vente), inoffensif (il n'est pas dans la liste des Rasput de la partie).
    // V0.8.1 : 'raise' : la tête sort d'autant plus haut, le ressort du modèle étiré d'autant (son bas ne bouge pas).
    // V0.8.2 : renvoie le ressort (RasputSpring), que les boulons contractent puis détendent (HubZero).
    // V0.8.8 (19, Note 12) : image collée sur la face intérieure du couvercle (le dessous quand il est fermé), centrée, large de
    // 'widthFraction' du couvercle, tournée de 'turnRight' degrés vers la droite (vue de devant la boîte, couvercle relevé). Elle suit
    // la charnière.
    public void AddLidImage(Texture2D image, float widthFraction, float turnRight)
    {
        if (image == null || image.width <= 0 || lid == null) return;
        // Encombrement du couvercle dans le repère de la charnière (comme sa boîte de collision, Freeze).
        Bounds b = GameArt.LocalBounds(lid);
        if (b.size.x < 0.01f) return;
        float w = Mathf.Min(b.size.x, b.size.z) * widthFraction;
        var mat = new Material(Shader.Find("Sprites/Default")) { name = "Couvercle_" + image.name, mainTexture = image };
        var quad = GameArt.Prim(PrimitiveType.Quad, lid, new Vector3(b.center.x, b.min.y - 0.004f, b.center.z), new Vector3(w, w / ImageAspects.Of(image), 1f), mat);
        quad.name = image.name;
        // Face vers le dessous du couvercle (-Y de la charnière), le haut de l'image vers le bord libre (+Z) ; puis tournée vers la
        // droite (sens horaire vu de face).
        quad.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Euler(0f, 0f, -turnRight);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Destroy(c);
        quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public RasputSpring Freeze(float lean, float raise = 0f)
    {
        State = Mood.Open;
        lidAngle = -118f;
        lid.localRotation = Quaternion.Euler(lidAngle, 0f, 0f);
        abyss.SetActive(true);
        bust.localPosition = Vector3.zero;
        bust.localRotation = Quaternion.Euler(0f, 0f, lean);
        head.localRotation = Quaternion.identity;
        Transform model = head.Find("Rasput");
        RasputSpring spring = model != null ? RasputSpring.Attach(model, head, NeckY) : null;
        if (spring != null) spring.Set(raise);
        // V0.8.5 (Note 02) : le couvercle relevé est solide (on ne le traverse plus) : une boîte de collision à sa mesure, qui suit la
        // charnière.
        Bounds lb = GameArt.LocalBounds(lid);
        if (lb.size.sqrMagnitude > 1e-4f)
        {
            var lidSolid = lid.gameObject.AddComponent<BoxCollider>();
            lidSolid.center = lb.center;
            lidSolid.size = Vector3.Max(lb.size, new Vector3(0.05f, 0.05f, 0.05f));
        }
        foreach (var c in GetComponents<BoxCollider>()) if (c.isTrigger) Destroy(c);
        Destroy(this);
        return spring;
    }

    // V0.8.2 : buste (tête et ressort), largeur et hauteur de la boîte (Hub 0).
    public Transform Bust => bust;
    public float Width => width;
    public const float BoxTop = BoxHeight;

    // Position des yeux peints dans le repère de la tête (réglée sur le modèle Meshy).
    const float EyeHeight = 0.437f, EyeDepth = 0.325f, EyeSpacing = 0.115f;

    // Visage de Rasput : la caméra de sa victime vient s'y coller (Note 04 du chapitre 4, KillCam).
    public float FaceLight => 1f;
    public Transform FaceHead => head;
    public float FaceZoom => 1f;
    public float FaceRoll => 0f;
    public bool FilmsExecution => false;
    public Transform FaceRoot => this != null ? transform : null;

    public void GetFace(out Vector3 center, out Vector3 forward, out float height)
    {
        center = head.TransformPoint(new Vector3(0f, EyeHeight - 0.06f, EyeDepth - 0.05f));
        forward = head.forward;
        height = 0.8f;
    }

    // Chez sa victime seulement, il ne rentre dans sa boîte (yeux rouges éteints, couvercle refermé) qu'une fois le face-à-face fini.
    bool filmed;

    public void SetFilmed(bool on)
    {
        filmed = on;
        ShowAnger();
    }

    void ShowAnger()
    {
        bool angry = State == Mood.Angry || filmed;
        angryEyes.SetActive(angry);
        angryLight.enabled = angry;
    }

    // État décidé par l'hôte. 'attacker' : joueur que Rasput frappe (coup de tête), vide sinon.
    public void SetState(Mood mood, bool smiling, string attacked)
    {
        Mood before = State;
        State = mood;
        Vector3 at = head.position;
        if (before == Mood.Closed && mood != Mood.Closed)
        {
            GameAudio.Play3D("jack_open", at, 1f, 30f, 0f);
            riseVelocity = 9f;
        }
        if (mood == Mood.Angry && before != Mood.Angry) GameAudio.Play3D("jack_growl", at, 1f, 25f, 0.05f);
        if (smiling && Time.time > smileUntil)
        {
            smileUntil = Time.time + GameRules.RasputSmile;
            riseVelocity += 4f;
            GameAudio.Play3D("jack_bells", at, 0.9f, 25f, 0.04f);
        }
        if (!smiling) smileUntil = 0f;
        if (!string.IsNullOrEmpty(attacked))
        {
            PlayerPresence target = null;
            foreach (var p in PlayerPresence.All) if (p.PlayerId == attacked) target = p;
            if (target != null)
            {
                attackTime = Time.time;
                attackDir = target.Position - head.position;
                GameAudio.Play3D("jack_hit", target.Position, 1f, 25f, 0.05f);
            }
        }
        ShowAnger();
        UpdateOutline();
    }

    // Nombre de joueurs tués depuis le début de la partie (décidé par l'hôte).
    public void SetKills(int kills)
    {
        Kills = kills;
        int wanted = Mathf.Clamp(kills, 0, PrintSpots.Length);
        while (prints.Count > wanted)
        {
            Destroy(prints[prints.Count - 1]);
            prints.RemoveAt(prints.Count - 1);
        }
        while (prints.Count < wanted) prints.Add(CreatePrint(PrintSpots[prints.Count]));
    }

    GameObject CreatePrint(Vector3 spot)
    {
        if (printMaterial == null)
            printMaterial = new Material(Shader.Find("Sprites/Default"))
            {
                name = "RasputPatte",
                mainTexture = Resources.Load<Texture2D>("Art/RasputPatte"),
                color = new Color(0.8f, 0.8f, 0.8f),
            };
        // Le haut de l'image est côté charnière ; sa droite est à droite d'un joueur placé devant la boîte.
        var position = new Vector3((0.5f - spot.x / ImageSize) * lidSize, lidTop, (width - lidSize) * 0.5f + spot.y / ImageSize * lidSize);
        float size = lidSize * PrintWidth;
        var print = GameArt.Prim(PrimitiveType.Quad, lid, position, new Vector3(size, size * PrintAspect, 1f), printMaterial);
        print.name = "Empreinte";
        print.transform.localRotation = Quaternion.Euler(90f, 180f + spot.z, 0f);
        return print;
    }

    // Contour blanc uniquement tant que Rasput dort dans sa boîte.
    protected override bool OutlineVisible => State == Mood.Closed;

    void Update()
    {
        float dt = Time.deltaTime;
        bool open = State != Mood.Closed || filmed;
        // Le couvercle s'ouvre avant que Rasput ne jaillisse, et se referme une fois qu'il est rentré.
        float lidTarget = open || rise > -Rise * 0.85f ? -118f : 0f;
        lidAngle = Mathf.MoveTowards(lidAngle, lidTarget, (open ? 600f : 240f) * dt);
        lid.localRotation = Quaternion.Euler(lidAngle, 0f, 0f);
        bool showAbyss = lidAngle < -20f;
        if (abyss.activeSelf != showAbyss) abyss.SetActive(showAbyss);

        // Ressort : Rasput jaillit avec du rebond, et redescend plus lentement.
        float target = open && lidAngle < -60f ? 0f : -Rise;
        riseVelocity += ((target - rise) * (open ? 90f : 40f) - riseVelocity * (open ? 6f : 11f)) * dt;
        rise += riseVelocity * dt;
        rise = Mathf.Max(rise, -Rise);
        bust.localPosition = new Vector3(0f, rise, 0f);

        // Regard fixé sur le joueur le plus proche ; sourire = dodelinement joyeux ; colère = tremblement.
        float wantYaw = 0f, wantPitch = 0f;
        PlayerPresence nearest = Nearest();
        // Juste après le coup de tête, il fixe encore sa victime (sa caméra est collée à son visage).
        bool staring = Time.time - attackTime < 2.2f || filmed;
        Vector3 lookAt = staring ? head.position + attackDir : nearest != null ? nearest.Position + Vector3.up * 0.5f : head.position;
        if (open && (nearest != null || staring))
        {
            Vector3 d = transform.InverseTransformDirection(lookAt - head.position);
            wantYaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -130f, 130f);
            wantPitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 35f);
        }
        float k = 1f - Mathf.Exp(-6f * dt);
        yaw = Mathf.LerpAngle(yaw, wantYaw, k);
        pitch = Mathf.Lerp(pitch, wantPitch, k);
        float roll = 0f;
        Vector3 shake = Vector3.zero;
        if (Time.time < smileUntil) roll = Mathf.Sin(Time.time * 9f) * 12f;
        if (State == Mood.Angry) shake = new Vector3(Mathf.Sin(Time.time * 61f), 0f, Mathf.Sin(Time.time * 53f)) * 0.025f;
        head.localRotation = Quaternion.Euler(pitch, yaw, roll);

        // Coup de tête : élan vers la victime puis retour.
        float ta = Time.time - attackTime;
        Vector3 lunge = Vector3.zero;
        if (ta < 0.45f)
        {
            float push = ta < 0.12f ? ta / 0.12f : 1f - (ta - 0.12f) / 0.33f;
            lunge = transform.InverseTransformDirection(attackDir.normalized) * push * 0.9f;
        }
        head.localPosition = new Vector3(0f, NeckY, 0f) + shake + lunge;
    }

    PlayerPresence Nearest()
    {
        PlayerPresence best = null;
        float bestSq = LookRange * LookRange;
        foreach (var p in PlayerPresence.All)
        {
            if (!p.Alive) continue;
            float sq = (p.Position - head.position).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = p; }
        }
        return best;
    }

    public override string Prompt
    {
        get
        {
            if (State == Mood.Closed) return Loc.T("Ouvrir la boîte de Rasput");
            var session = GameSession.Instance;
            ItemType held = session != null ? session.SelectedItem : ItemType.None;
            if (held != ItemType.None) return Loc.T("Vendre");
            // En colère : aucun texte affiché.
            return State == Mood.Angry ? "" : Loc.T("Rasput attend un objet");
        }
    }
    public override void Interact() => GameSession.Instance.InteractRasput();
}

// V0.8.1 (17.3) : ressort du Rasput du Hub 0, étiré ou contracté dans une copie du maillage (Rasput.fbx est importé lisible pour cela).
// Tout ce qui est sous SpringTop (le ressort, repère du modèle, bas du modèle à 0) suit 'raise' : son bas ne bouge pas, son haut monte
// (ou descend) de 'raise' avec la tête. V0.8.2 : réglable à chaque image (le premier boulon le contracte, le second le détend).
public class RasputSpring : MonoBehaviour
{
    // Haut du ressort dans le modèle : la collerette commence juste au-dessus.
    const float SpringTop = 0.63f;

    Mesh mesh;
    Vector3[] source, current;
    float[] weight;
    Vector3 down;
    Transform head;
    float neckY;
    public float Raise { get; private set; }

    public static RasputSpring Attach(Transform holder, Transform head, float neckY)
    {
        var mf = holder.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return null;
        var spring = holder.gameObject.AddComponent<RasputSpring>();
        Matrix4x4 toHolder = holder.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        spring.mesh = Object.Instantiate(mf.sharedMesh);
        spring.mesh.name = "RasputRessort";
        spring.mesh.MarkDynamic();
        spring.source = mf.sharedMesh.vertices;
        spring.current = (Vector3[])spring.source.Clone();
        spring.weight = new float[spring.source.Length];
        for (int i = 0; i < spring.source.Length; i++)
        {
            float y = toHolder.MultiplyPoint3x4(spring.source[i]).y;
            spring.weight[i] = y < SpringTop ? (SpringTop - y) / SpringTop : 0f;
        }
        // Le bas du ressort descend (dans le repère du maillage) de 'raise' par unité de poids.
        spring.down = toHolder.inverse.MultiplyVector(Vector3.down);
        spring.head = head;
        spring.neckY = neckY;
        mf.sharedMesh = spring.mesh;
        return spring;
    }

    public void Set(float raise)
    {
        Raise = raise;
        for (int i = 0; i < source.Length; i++)
            current[i] = weight[i] > 0f ? source[i] + down * (weight[i] * raise) : source[i];
        mesh.vertices = current;
        mesh.RecalculateBounds();
        if (head != null) head.localPosition = new Vector3(0f, neckY + raise, 0f);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
