using System.Collections.Generic;
using UnityEngine;

// V0.8 (17.3) : le Hub 0, au bout du tunnel caché de la Salle du Tableau. Un Hub sans Bouton Rouge, sans Écran des Logs, sans porte
// de sortie. Son Terminal ne vend rien (il affiche son message, en noir) ; son Rasput est sorti de sa boîte, immobile, inoffensif,
// et ce n'est plus un objet interactif. Tout y est terne : couleurs grisées et effacées, lumières un peu plus faibles, qui clignotent
// parfois frénétiquement (effet visuel, propre à chaque joueur : rien ne passe par le réseau).
// V0.8.2 (17.3) :
// - Au dos de la boîte de Rasput, deux boulons (HubBolt), objets interactifs pour qui a la Clef à Molette en main. Le premier retiré
//   contracte le ressort (la tête descend un peu) ; le second le détend : la tête et son ressort sont propulsés et retombent plus loin.
//   La boîte, vide, ne bloque plus personne : y entrer, c'est tomber dans le noir, jusqu'au Bureau SYM (GameSession.FallIntoRasputBox).
//   État tenu par l'hôte (GameSession.BoltBits).
// - Au centre, le podium du Bouton Rouge (sans le bouton) porte un Métronome en marche, tourné vers l'entrée ; il ne fait pas pencher
//   la tête des joueurs restés dans la Salle du Tableau.
// - L'Écran des manches affiche l'Expérience 114, en noir sur fond blanc. V0.8.3 (Note 02) : il n'y en a plus.
public class HubZero : MonoBehaviour
{
    public static HubZero Current { get; private set; }

    // Couleurs : un peu grisées et ternies ; lumières un peu plus faibles que dans les autres Hubs.
    const float Washout = 0.4f, Dull = 0.92f, LightPower = 0.8f;
    const float RasputLean = 11f;
    // V0.8.1 : sa tête sort un peu plus haut de la boîte, sur un ressort étiré d'autant.
    const float RasputRaise = 0.25f;
    // V0.8.2 : ressort contracté (premier boulon), puis détendu d'un coup (second boulon) avant que la tête ne s'envole.
    const float ContractedRaise = 0.1f, ReleasedRaise = 0.75f, FlyingRaise = 0.4f;
    // V0.8.5 (Note 03) : hauteur du son du ressort (Cloche_Ressort) quand la tête est propulsée.
    const float SpringPitch = 0.6f;
    const float ContractTime = 0.4f, ReleaseTime = 0.1f, FlightTime = 1.05f, FlightApex = 2.6f, HopTime = 0.35f, HopHeight = 0.35f;
    // La tête retombe couchée sur le flanc, contre la face avant de la boîte (repère de la boîte : +Z devant, vers le centre du Hub),
    // après un petit rebond vers elle : elle sert de marche pour sauter dans la boîte (un saut monte les pieds à 1,08 m environ ; la tête
    // couchée fait 1,24 m : un peu enfoncée dans le sol, sa marche s'arrête à 0,95 m ; les rebords solides à 1,85 m).
    static readonly Vector3 HopStep = new Vector3(0f, 0f, -0.45f);
    const float HeadSink = 0.12f, StepTop = 0.95f, StepGap = 0.02f;
    // Boulons, au dos de la boîte (repère de la boîte, vus de derrière : le premier à gauche, le second à droite, un peu plus bas).
    static readonly Vector3[] BoltSpots = { new Vector3(-0.26f, 1.02f, 0f), new Vector3(0.26f, 0.9f, 0f) };

    Light[] lights;
    float[] power;
    float nextBurst, burstEnd, nextToggle;

    Transform box, bust;
    RasputSpring spring;
    Collider solid;
    float boxWidth;
    readonly HubBolt[] bolts = new HubBolt[2];
    // Animations : ressort (de/à, temps), envol de la tête (temps, -1 : aucun).
    float springFrom, springTo, springTime = -1f, springDuration;
    float launchTime = -1f;
    Vector3 flightFrom;
    Quaternion flightFromRot, landedRot;
    Vector3 landedPos;
    bool empty;
    // Chocs de la tête au sol pendant sa chute : 0 aucun, 1 la chute, 2 la fin du rebond.
    int hits;
    // V0.8.5 : milieu de la tête dans le repère du buste (échelle comprise), et tour complet de la tête pendant son envol.
    Vector3 headMiddle = Vector3.up * 0.6f;
    const float FlightTurn = 360f;

    const float LidImageWidth = 0.62f, LidImageTurn = 20f;

    public static void Dress(WorldBuilder.HubRefs h)
    {
        var terminal = TerminalStation.Create(h.terminalAnchor);
        terminal.Mute = true;
        var rasput = Rasput.Create(h.rasputAnchor);
        Transform bust = rasput.Bust;
        float width = rasput.Width;
        Collider solid = null;
        foreach (var c in rasput.GetComponents<BoxCollider>()) if (!c.isTrigger) solid = c;
        Transform box = rasput.transform;
        var spring = rasput.Freeze(RasputLean, RasputRaise);
        // V0.8.8 (19, Note 12) : "Out of Order" sous le couvercle relevé, centré, tourné de 20° vers la droite.
        rasput.AddLidImage(TableauxArt.OutOfOrder, LidImageWidth, LidImageTurn);
        var hz = h.root.gameObject.AddComponent<HubZero>();
        hz.box = box;
        hz.bust = bust;
        hz.spring = spring;
        hz.solid = solid;
        hz.boxWidth = width;
        // Face arrière de la boîte (celle du modèle, moins profond que large).
        Transform boxModel = box.Find("RasputBox");
        float back = boxModel != null ? GameArt.LocalBounds(boxModel).min.z : -width * 0.5f;
        for (int i = 0; i < hz.bolts.Length; i++)
            hz.bolts[i] = HubBolt.Create(box, i, BoltSpots[i] + new Vector3(0f, 0f, back));
        hz.BuildHole(boxModel != null ? GameArt.LocalBounds(boxModel) : new Bounds(Vector3.up * Rasput.BoxTop * 0.5f, new Vector3(width, Rasput.BoxTop, width)));
        Podium(h.buttonAnchor);
        Stakes(h);
        Washed(h.root);
        // L'Écran des manches : fond blanc, texte noir (après le grisage, qui le ternirait). V0.8.3 (Note 02) : supprimé.
        if (h.roundBoardText != null) BoardColors(h.roundBoardText);
        hz.lights = h.root.GetComponentsInChildren<Light>(true);
        hz.power = new float[hz.lights.Length];
        for (int i = 0; i < hz.lights.Length; i++)
        {
            // Les lampes du chapiteau seulement (pas la lueur de colère de Rasput, éteinte).
            hz.power[i] = hz.lights[i].intensity * LightPower;
            hz.lights[i].intensity = hz.power[i];
        }
        hz.nextBurst = Time.time + Random.Range(3f, 8f);
        h.hubProbe.RenderProbe();
        Current = hz;
        hz.ApplyBolts(GameSession.BoltBits, -1);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    // ---------- Pieux (V0.8.5, 18 Note 06) ----------

    // Huit pieux de bois (modèle Meshy "Pieu") plantés dans le gravier, tout près de la piste rouge centrale, chacun penché de 4 à 8°
    // d'un côté au hasard ; une tête de chien (les têtes de décoration de la zone 1, une par skin) empalée sur chacun, le bout du pieu
    // ressortant par le haut du crâne. Tirés d'après la position du Hub : identiques chez tous les joueurs, sans message réseau.
    // V0.8.5 : têtes deux fois plus grosses (1,1 m de haut au lieu de 0,55) ; la base du cou reste à 1,58 m du sol et le pieu,
    // allongé d'autant, dépasse de 'StakeTipOut' au-dessus de la tête.
    const int StakeCount = 8;
    const float StakeNeck = 1.58f, StakeHeadSize = 1.1f, StakeTipOut = 0.2f;
    const float StakeHeight = StakeNeck + StakeHeadSize + StakeTipOut, StakeRing = 4.3f, StakeSink = 0.15f;
    const float StakeLeanMin = 4f, StakeLeanMax = 8f;

    static void Stakes(WorldBuilder.HubRefs h)
    {
        var root = new GameObject("Pieux").transform;
        root.SetParent(h.root, false);
        var rnd = new System.Random(Mathf.RoundToInt(h.center.x * 7f + h.center.z * 13f) ^ 0x5EED);
        // Places libres autour de la piste : ni devant la boîte de Rasput ou le Terminal, ni sur le chemin de l'entrée (au sud).
        var avoid = new List<Vector3>();
        foreach (Transform a in new[] { h.rasputAnchor, h.terminalAnchor })
            if (a != null) avoid.Add(h.root.InverseTransformPoint(a.position));
        var spots = new List<Vector3>();
        float start = (float)rnd.NextDouble() * 360f;
        for (int k = 0; k < 48 && spots.Count < StakeCount; k++)
        {
            float angle = start + k * (360f / 48f) * 7f;
            float radius = StakeRing + (float)rnd.NextDouble() * 0.9f;
            Vector3 p = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            if (p.z < 0f && Mathf.Abs(p.x) < 1.8f) continue;
            bool ok = true;
            foreach (var a in avoid) if (new Vector2(p.x - a.x, p.z - a.z).sqrMagnitude < 2.4f * 2.4f) ok = false;
            foreach (var q in spots) if ((p - q).sqrMagnitude < 1.6f * 1.6f) ok = false;
            if (ok) spots.Add(p);
        }
        int first = rnd.Next(StakeCount);
        for (int i = 0; i < spots.Count; i++)
        {
            var stake = new GameObject("Pieu" + (i + 1)).transform;
            stake.SetParent(root, false);
            stake.localPosition = spots[i] + Vector3.down * StakeSink;
            float lean = Mathf.Lerp(StakeLeanMin, StakeLeanMax, (float)rnd.NextDouble());
            float side = (float)rnd.NextDouble() * 360f;
            stake.localRotation = Quaternion.Euler(0f, side, 0f) * Quaternion.Euler(lean, 0f, 0f) * Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
            float length = StakeHeight + StakeSink;
            var model = GameArt.SpawnModel("Pieu", stake, length);
            if (model == null)
            {
                Material wood = GameArt.Lit("PieuBois", new Color(0.36f, 0.27f, 0.18f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.15f);
                GameArt.Prim(PrimitiveType.Cylinder, stake, new Vector3(0f, length * 0.5f, 0f), new Vector3(0.09f, length * 0.5f, 0.09f), wood);
            }
            // Collision : le fût seul (la tête ne bloque pas).
            foreach (var c in stake.GetComponentsInChildren<Collider>()) Destroy(c);
            var col = stake.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, length * 0.5f, 0f);
            col.height = length;
            col.radius = 0.08f;
            // La tête enfilée sur le pieu (penchée avec lui), la base du cou sur son axe, tournée vers le centre du Hub : le pieu la
            // traverse du cou jusqu'au sommet du crâne, d'où sort sa pointe.
            Vector3 axis = stake.localRotation * Vector3.up;
            Vector3 neck = stake.localPosition + axis * (StakeSink + StakeNeck);
            Vector3 toCenter = -spots[i];
            toCenter.y = 0f;
            Quaternion face = Quaternion.LookRotation(toCenter.normalized) * Quaternion.Euler(0f, ((float)rnd.NextDouble() - 0.5f) * 50f, 0f);
            DogHeads.SpawnVariant(root, neck, Quaternion.FromToRotation(Vector3.up, axis) * face, StakeHeadSize, first + i);
        }
    }

    // ---------- Podium et Métronome ----------

    // Hauteur du plateau du podium (sans le dôme du Bouton Rouge).
    const float PodiumHeight = 1.1f, DomeCut = 0.74f;
    // Plateau qui ferme le podium coupé : épaisseur, et hauteur de la bande où l'on mesure le bord de la coupe.
    // 'CapFit' : le plateau un peu en retrait du bord mesuré (la collerette du dôme le dépassait), à fleur du corps du podium.
    const float CapThickness = 0.03f, RimBand = 0.04f, CapFit = 0.95f;

    static void Podium(Transform anchor)
    {
        var podium = new GameObject("Podium").transform;
        podium.SetParent(anchor, false);
        float top = PodiumHeight * DomeCut;
        var model = GameArt.SpawnModel("RedButton", podium, PodiumHeight);
        float capRadius = 0f;
        if (model == null || !CutAbove(podium, model, top, out capRadius))
        {
            if (model != null) Destroy(model);
            Material red = GameArt.Lit("PodiumRouge", new Color(0.62f, 0.08f, 0.1f), null, 0.4f);
            GameArt.Prim(PrimitiveType.Cylinder, podium, new Vector3(0f, top * 0.5f, 0f), new Vector3(1f, top * 0.5f, 1f), red);
        }
        // Un plateau plein là où le dôme a été coupé : on ne voit plus à travers le podium.
        if (capRadius > 0f)
        {
            Material capMat = GameArt.Lit("PodiumPlateau", new Color(0.6f, 0.1f, 0.11f), GameArt.Noise("wood", 64, 0.85f, 0.15f, 5), 0.35f);
            GameArt.Prim(PrimitiveType.Cylinder, podium, new Vector3(0f, top - CapThickness * 0.5f, 0f),
                new Vector3(capRadius * 2f * CapFit, CapThickness * 0.5f, capRadius * 2f * CapFit), capMat);
        }
        foreach (var c in podium.GetComponentsInChildren<Collider>()) Destroy(c);
        var solid = podium.gameObject.AddComponent<CapsuleCollider>();
        solid.center = new Vector3(0f, top * 0.5f, 0f);
        solid.height = top;
        solid.radius = 0.5f;
        // Le Métronome posé dessus, tourné vers l'entrée (le tunnel, au sud du Hub 0), en marche : un vrai objet Métronome, ramassable,
        // posé par l'hôte (une fois par partie).
        GameSession.Instance?.PlaceHubZeroMetronome(podium.TransformPoint(Vector3.up * top), podium.eulerAngles.y + 180f);
    }

    // V0.8.2 : aucune musique dans le Hub 0, dans le tunnel caché qui y mène depuis la Salle du Tableau, ni dans le Bureau SYM.
    public static bool Silent(Vector3 p)
    {
        if (ControlWing.InSymOffice(p)) return true;
        if (Current == null) return false;
        if (Holds(p)) return true;
        // Le tunnel part du sud du Hub 0 (son -Z), sur toute sa longueur, jusqu'au mur du bord de zone.
        Vector3 l = Current.transform.InverseTransformPoint(p);
        return Mathf.Abs(l.x) < TunnelHalfWidth && l.y > -2f && l.y < 6f
            && l.z < -WorldBuilder.HubRadius + 1f && l.z > -WorldBuilder.HubRadius - GameRules.PaintingTunnelLength - TunnelSlack;
    }

    const float TunnelHalfWidth = 2.5f, TunnelSlack = 2f;

    // Point dans le Hub 0 (sous son chapiteau) ?
    public static bool Holds(Vector3 p)
    {
        if (Current == null) return false;
        Vector3 d = p - Current.transform.position;
        return Mathf.Abs(d.y) < 8f && new Vector2(d.x, d.z).magnitude < WorldBuilder.HubRadius + 1f;
    }

    // Garde du modèle (maillage lisible) ce qui est sous 'height' (repère du podium) : le plateau, sans le dôme. Faux si impossible.
    static bool CutAbove(Transform frame, GameObject model, float height, out float rimRadius)
    {
        bool cut = false;
        rimRadius = 0f;
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
        {
            Mesh src = mf.sharedMesh;
            if (src == null || !src.isReadable) return false;
            Matrix4x4 toFrame = frame.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3[] v = src.vertices;
            var copy = Object.Instantiate(src);
            copy.name = src.name + "SansDome";
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    if (toFrame.MultiplyPoint3x4(v[tris[t]]).y > height || toFrame.MultiplyPoint3x4(v[tris[t + 1]]).y > height
                        || toFrame.MultiplyPoint3x4(v[tris[t + 2]]).y > height) continue;
                    kept.Add(tris[t]);
                    kept.Add(tris[t + 1]);
                    kept.Add(tris[t + 2]);
                    // Bord du haut, là où le dôme est coupé : rayon du disque qui ferme le podium.
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = toFrame.MultiplyPoint3x4(v[tris[t + k]]);
                        if (p.y > height - RimBand) rimRadius = Mathf.Max(rimRadius, new Vector2(p.x, p.z).magnitude);
                    }
                }
                copy.SetTriangles(kept, s);
            }
            copy.RecalculateBounds();
            mf.sharedMesh = copy;
            cut = true;
        }
        return cut;
    }

    // ---------- Écran des manches ----------

    static void BoardColors(TextMesh board)
    {
        if (board == null) return;
        board.color = Color.black;
        Transform bg = board.transform.parent.Find("Fond");
        if (bg != null && bg.GetComponent<Renderer>() != null)
            bg.GetComponent<Renderer>().sharedMaterial = GameArt.Unlit("EcranBlancHub0", new Color(0.93f, 0.93f, 0.91f));
    }

    const int BoardColumns = 34;
    static string boardCache, boardTitle;
    static int boardSubjects = -1;

    // Texte de l'Écran des manches du Hub 0, traduit ; 'subjects' : joueurs connectés au premier Bouton Rouge.
    public static string BoardText(int subjects)
    {
        string title = Loc.T("Expérience 114");
        if (subjects == boardSubjects && ReferenceEquals(title, boardTitle) && boardCache != null) return boardCache;
        boardSubjects = subjects;
        boardTitle = title;
        boardCache = "<size=150>" + title + "</size>\n\n" + Wrap(Loc.F("Nombre de sujets : {0}", subjects)) + "\n" + Wrap(Loc.T("Durée : indéterminée"))
            + "\n" + Wrap(Loc.T("Objet d'analyse : Appliquer l'expérience à son créateur. Je pense que cela devrait apporter matière à réfléchir."));
        return boardCache;
    }

    // Retours à la ligne entre les mots : l'écran n'en fait pas.
    static string Wrap(string text)
    {
        var sb = new System.Text.StringBuilder();
        int line = 0;
        foreach (string word in text.Split(' '))
        {
            if (line > 0 && line + 1 + word.Length > BoardColumns)
            {
                sb.Append('\n');
                line = 0;
            }
            else if (line > 0)
            {
                sb.Append(' ');
                line++;
            }
            sb.Append(word);
            line += word.Length;
        }
        return sb.ToString();
    }

    // ---------- Boulons, ressort et tête propulsée ----------

    // 'bits' : boulons retirés ; 'animated' : celui qui vient de sauter (-1 : tout est mis en place d'un coup).
    public void ApplyBolts(int bits, int animated)
    {
        int count = (bits & 1) + ((bits >> 1) & 1);
        for (int i = 0; i < bolts.Length; i++)
            if (bolts[i] != null) bolts[i].SetRemoved((bits & (1 << i)) != 0, i == animated, count >= 2 ? 1.12f : 1f);
        if (animated < 0)
        {
            springTime = launchTime = -1f;
            if (count >= 2) PlaceLanded();
            else
            {
                SetEmpty(false);
                bust.localPosition = Vector3.zero;
                bust.localRotation = Quaternion.Euler(0f, 0f, RasputLean);
                spring?.Set(count == 1 ? ContractedRaise : RasputRaise);
            }
            return;
        }
        if (count == 1) StartSpring(ContractedRaise, ContractTime);
        else if (count >= 2 && !empty && launchTime < 0f)
        {
            StartSpring(ReleasedRaise, ReleaseTime);
            launchTime = 0f;
        }
    }

    void StartSpring(float to, float duration)
    {
        if (spring == null) return;
        springFrom = spring.Raise;
        springTo = to;
        springDuration = duration;
        springTime = 0f;
    }

    // Pose de la tête retombée : couchée sur le côté, au sol, devant la boîte.
    // Pose de la tête retombée : couchée sur le flanc, le long de la face avant de la boîte, centrée devant elle.
    void LandingPose(out Vector3 pos, out Quaternion rot)
    {
        rot = Quaternion.Euler(0f, 0f, 90f);
        Vector3 savedPos = bust.localPosition;
        Quaternion savedRot = bust.localRotation;
        bust.localPosition = Vector3.zero;
        bust.localRotation = rot;
        // Boîte englobante exacte (sommets du maillage, lisible : celui du ressort étiré) dans le repère de la boîte.
        Bounds b = new Bounds();
        bool first = true;
        foreach (var mf in bust.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled || !mf.gameObject.activeInHierarchy || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Matrix4x4 toBox = box.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3[] v = mf.sharedMesh.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = toBox.MultiplyPoint3x4(v[i]);
                if (first) b = new Bounds(p, Vector3.zero); else b.Encapsulate(p);
                first = false;
            }
        }
        if (first) b = new Bounds(Vector3.up * 0.62f, new Vector3(2.4f, 1.24f, 1.24f));
        bust.localPosition = savedPos;
        bust.localRotation = savedRot;
        pos = new Vector3(-b.center.x, -b.min.y - HeadSink, boxFront + StepGap - b.min.z);
        stepSize = new Vector3(b.size.x * 0.9f, StepTop, b.size.z * 0.9f);
        stepCenter = new Vector3(0f, StepTop * 0.5f, boxFront + StepGap + b.size.z * 0.5f);
    }

    // La marche (la tête couchée) : solide, à 1 m de haut, une fois la tête retombée.
    Vector3 stepSize, stepCenter;
    BoxCollider step;

    void SetStep(bool on)
    {
        if (on && step == null)
        {
            var go = new GameObject("MarcheTete");
            go.transform.SetParent(box, false);
            step = go.AddComponent<BoxCollider>();
        }
        if (step == null) return;
        step.center = stepCenter;
        step.size = stepSize;
        step.enabled = on;
    }

    void PlaceLanded()
    {
        SetEmpty(true);
        spring?.Set(FlyingRaise);
        LandingPose(out landedPos, out landedRot);
        bust.localPosition = landedPos;
        bust.localRotation = landedRot;
        SetStep(true);
    }

    void Update()
    {
        AnimateRasput();
        CheckFall();
        Flicker();
    }

    void AnimateRasput()
    {
        if (springTime >= 0f && spring != null)
        {
            springTime += Time.deltaTime;
            float k = Mathf.Clamp01(springTime / springDuration);
            // Le ressort se contracte avec un petit rebond ; il se détend d'un coup.
            float ease = springTo < springFrom ? 1f - Mathf.Exp(-6f * k) * Mathf.Cos(k * 9f) : k * k;
            spring.Set(Mathf.LerpUnclamped(springFrom, springTo, k >= 1f ? 1f : ease));
            if (k >= 1f) springTime = -1f;
        }
        if (launchTime < 0f) return;
        launchTime += Time.deltaTime;
        float t = launchTime - ReleaseTime;
        if (t < 0f) return;
        if (!empty)
        {
            // La tête quitte la boîte : Cloche_Ressort, entendu par tous.
            SetEmpty(true);
            springTime = -1f;
            spring?.Set(FlyingRaise);
            flightFrom = bust.localPosition + Vector3.up * (ReleasedRaise - FlyingRaise);
            flightFromRot = bust.localRotation;
            LandingPose(out landedPos, out landedRot);
            // V0.8.5 : milieu de la tête (et de son ressort), dans le repère du buste : c'est lui qui suit la parabole.
            // (D'après les maillages : leurs rendus peuvent être coupés à distance.)
            Bounds lb = new Bounds();
            bool any = false;
            foreach (var mf in bust.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toBust = bust.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 v = toBust.MultiplyPoint3x4(new Vector3((corner & 1) == 0 ? mb.min.x : mb.max.x,
                        (corner & 2) == 0 ? mb.min.y : mb.max.y, (corner & 4) == 0 ? mb.min.z : mb.max.z));
                    if (any) lb.Encapsulate(v); else lb = new Bounds(v, Vector3.zero);
                    any = true;
                }
            }
            Vector3 s = bust.localScale;
            Vector3 c = any ? lb.center : Vector3.up * 0.6f;
            headMiddle = new Vector3(c.x * s.x, c.y * s.y, c.z * s.z);
            // V0.8.5 (Note 03) : plus grave (avant : 0,8).
            GameAudio.Play3D("cloche_spring", bust.position + Vector3.up * 2f, 1f, 30f, 0f, SpringPitch);
            hits = 0;
        }
        Vector3 hopFrom = landedPos - HopStep;
        if (t < FlightTime)
        {
            // Envol : une parabole jusqu'au point de chute. V0.8.5 : trajectoire lisse. C'est le milieu de la tête qui suit la parabole
            // (avant : le pied du buste, et la tête, tournant autour de lui, partait dans tous les sens) ; elle fait un seul tour, vers
            // l'avant, autour d'un axe fixe (l'axe X de la boîte), pendant qu'elle se couche peu à peu sur le flanc (avant : deux
            // rotations mêlées, autour d'axes qui tournaient avec elle).
            float k = t / FlightTime;
            Quaternion lean = Quaternion.Slerp(flightFromRot, landedRot, Mathf.SmoothStep(0f, 1f, k));
            Quaternion rot = Quaternion.AngleAxis(FlightTurn * k, Vector3.right) * lean;
            Vector3 from = flightFrom + flightFromRot * headMiddle, to = hopFrom + landedRot * headMiddle;
            Vector3 mid = Vector3.Lerp(from, to, k);
            mid.y += FlightApex * 4f * k * (1f - k);
            bust.localPosition = mid - rot * headMiddle;
            bust.localRotation = rot;
            return;
        }
        // V0.8.2 : la tête heurte le sol (Simple_Hit, entendu par tous), puis plus doucement à la fin de son rebond.
        if (hits == 0)
        {
            hits = 1;
            GameAudio.Play3D("simple_hit", bust.position, 1f, 25f, 0.05f);
        }
        float h = (t - FlightTime) / HopTime;
        if (h < 1f)
        {
            // Un petit rebond, puis elle reste couchée.
            Vector3 p = Vector3.Lerp(hopFrom, landedPos, h);
            p.y += HopHeight * 4f * h * (1f - h);
            bust.localPosition = p;
            bust.localRotation = landedRot;
            return;
        }
        bust.localPosition = landedPos;
        bust.localRotation = landedRot;
        launchTime = -1f;
        SetStep(true);
        if (hits == 1)
        {
            hits = 2;
            GameAudio.Play3D("simple_hit", bust.position, 0.5f, 20f, 0.05f, 1.15f);
        }
    }

    // ---------- La boîte vide : un trou noir, un puits ----------
    // V0.8.2 : ses rebords restent solides (on ne tombe pas en les touchant) : il faut sauter dedans. Son fond est un trou noir : le sol
    // du Hub ne porte plus le joueur local qui est dans la boîte, il tombe de quelques mètres dans un puits noir, puis arrive dans le
    // Bureau SYM par un toboggan qui débouche par son mur ouest (V0.8.6 ; GameSession.FallIntoRasputBox).
    // 'RimHeight' : haut des rebords solides, un peu sous le bord visible (1,95 m) : depuis la tête couchée, un saut passe par-dessus.
    // V0.8.5 : le puits (noir, sans collision) est assez profond pour la seconde de chute (la chute du personnage est 1,69 fois plus
    // rapide que la gravité : environ 17 m en 1 s).
    const float RimThickness = 0.1f, RimHeight = 1.85f, ShaftDepth = 30f, FallStart = 0.3f;
    float boxFront;

    GameObject rims, hole, shaft;
    float innerHalfX, innerHalfZ, innerCenterX, innerCenterZ;
    Collider[] floorColliders;
    Collider[] playerColliders;
    bool floorIgnored;

    void BuildHole(Bounds b)
    {
        boxFront = b.max.z;
        innerCenterX = b.center.x;
        innerCenterZ = b.center.z;
        innerHalfX = b.extents.x - RimThickness;
        innerHalfZ = b.extents.z - RimThickness;
        // Rebords : quatre parois pleines (la boîte entière était un seul bloc).
        rims = new GameObject("Rebords");
        rims.transform.SetParent(box, false);
        void Rim(Vector3 c, Vector3 s)
        {
            var col = rims.AddComponent<BoxCollider>();
            col.center = c;
            col.size = s;
        }
        float h = RimHeight;
        Rim(new Vector3(b.min.x + RimThickness * 0.5f, h * 0.5f, b.center.z), new Vector3(RimThickness, h, b.size.z));
        Rim(new Vector3(b.max.x - RimThickness * 0.5f, h * 0.5f, b.center.z), new Vector3(RimThickness, h, b.size.z));
        Rim(new Vector3(b.center.x, h * 0.5f, b.min.z + RimThickness * 0.5f), new Vector3(b.size.x, h, RimThickness));
        Rim(new Vector3(b.center.x, h * 0.5f, b.max.z - RimThickness * 0.5f), new Vector3(b.size.x, h, RimThickness));
        rims.SetActive(false);
        // Le fond : du noir.
        Material black = GameArt.Unlit("NoirPuits", Color.black);
        hole = GameArt.Prim(PrimitiveType.Quad, box, new Vector3(innerCenterX, 0.04f, innerCenterZ), new Vector3(innerHalfX * 2f, innerHalfZ * 2f, 1f), black);
        hole.name = "TrouNoir";
        hole.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Destroy(hole.GetComponent<Collider>());
        hole.SetActive(false);
        // Le puits sous le sol du Hub : parois et fond pleins, noirs.
        shaft = new GameObject("Puits");
        shaft.transform.SetParent(box, false);
        float sy = -ShaftDepth * 0.5f - 0.02f, w = innerHalfX * 2f, d = innerHalfZ * 2f;
        void Wall(Vector3 c, Vector3 s)
        {
            var go = GameArt.Prim(PrimitiveType.Cube, shaft.transform, c, s, black);
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Wall(new Vector3(innerCenterX - innerHalfX - 0.05f, sy, innerCenterZ), new Vector3(0.1f, ShaftDepth, d + 0.2f));
        Wall(new Vector3(innerCenterX + innerHalfX + 0.05f, sy, innerCenterZ), new Vector3(0.1f, ShaftDepth, d + 0.2f));
        Wall(new Vector3(innerCenterX, sy, innerCenterZ - innerHalfZ - 0.05f), new Vector3(w, ShaftDepth, 0.1f));
        Wall(new Vector3(innerCenterX, sy, innerCenterZ + innerHalfZ + 0.05f), new Vector3(w, ShaftDepth, 0.1f));
        Wall(new Vector3(innerCenterX, -ShaftDepth - 0.07f, innerCenterZ), new Vector3(w + 0.2f, 0.1f, d + 0.2f));
        shaft.SetActive(false);
    }

    void SetEmpty(bool value)
    {
        empty = value;
        if (solid != null) solid.enabled = !value;
        if (rims != null) rims.SetActive(value);
        if (hole != null) hole.SetActive(value);
        if (shaft != null) shaft.SetActive(value);
        if (!value)
        {
            IgnoreFloor(false);
            SetStep(false);
        }
    }

    // Le sol du Hub sous la boîte (et tout ce qui porte le joueur à cet endroit), hors de la boîte et de son puits.
    void FindFloor()
    {
        var found = new List<Collider>();
        Vector3 from = box.TransformPoint(new Vector3(innerCenterX, 0.6f, innerCenterZ));
        foreach (var hit in Physics.RaycastAll(from, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.collider.transform.IsChildOf(box) && !found.Contains(hit.collider)) found.Add(hit.collider);
        floorColliders = found.ToArray();
    }

    void IgnoreFloor(bool on)
    {
        if (on == floorIgnored) return;
        floorIgnored = on;
        if (floorColliders == null || playerColliders == null) return;
        foreach (var f in floorColliders)
            foreach (var p in playerColliders)
                if (f != null && p != null) Physics.IgnoreCollision(f, p, on);
    }

    // Le joueur local dans la boîte vide : le sol ne le porte plus ; au fond du puits, il arrive au Bureau SYM.
    void CheckFall()
    {
        if (!empty || box == null) return;
        var session = GameSession.Instance;
        PlayerPresence me = session != null ? session.LocalPresence : null;
        if (me == null || !me.Alive)
        {
            IgnoreFloor(false);
            return;
        }
        Vector3 local = box.InverseTransformPoint(me.transform.position);
        bool inside = Mathf.Abs(local.x - innerCenterX) < innerHalfX && Mathf.Abs(local.z - innerCenterZ) < innerHalfZ
            && local.y < Rasput.BoxTop && local.y > -ShaftDepth;
        if (inside && (playerColliders == null || playerColliders.Length == 0 || playerColliders[0] == null))
        {
            IgnoreFloor(false);
            playerColliders = me.GetComponentsInChildren<Collider>();
        }
        if (inside && floorColliders == null) FindFloor();
        IgnoreFloor(inside);
        // V0.8.5 : la chute vers le Bureau SYM commence dès qu'il passe sous le sol du Hub (avant : 2,4 m plus bas, et on pouvait
        // bouger d'ici là) ; elle est recentrée au milieu de la boîte.
        if (inside && local.y < -FallStart)
            session.FallIntoRasputBox(box.TransformPoint(new Vector3(innerCenterX, local.y, innerCenterZ)));
    }

    // Matériaux recopiés (ils sont partagés avec les autres Hubs), couleur grisée ; les textes des écrans gardent la leur.
    static void Washed(Transform root)
    {
        var copies = new Dictionary<Material, Material>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<TextMesh>() != null || r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !m.HasProperty("_Color")) continue;
                if (!copies.TryGetValue(m, out var copy))
                {
                    copy = new Material(m) { name = m.name + " (Hub 0)" };
                    Color c = m.color;
                    float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    Color faded = Color.Lerp(c, new Color(grey, grey, grey, c.a), Washout) * Dull;
                    faded.a = c.a;
                    copy.color = faded;
                    if (copy.HasProperty("_Glossiness")) copy.SetFloat("_Glossiness", copy.GetFloat("_Glossiness") * 0.6f);
                    copies[m] = copy;
                }
                mats[i] = copy;
            }
            r.sharedMaterials = mats;
        }
    }

    void Flicker()
    {
        if (lights == null) return;
        float t = Time.time;
        if (t >= burstEnd && t >= nextBurst)
        {
            // Une crise de clignotement : 0,4 à 1,6 s, puis 4 à 12 s de calme.
            burstEnd = t + Random.Range(0.4f, 1.6f);
            nextBurst = burstEnd + Random.Range(4f, 12f);
            nextToggle = t;
        }
        if (t < burstEnd)
        {
            if (t < nextToggle) return;
            nextToggle = t + Random.Range(0.03f, 0.09f);
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) lights[i].intensity = power[i] * (Random.value < 0.45f ? Random.Range(0f, 0.15f) : Random.Range(0.7f, 1.15f));
            return;
        }
        if (nextToggle >= 0f)
        {
            nextToggle = -1f;
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].intensity = power[i];
        }
    }
}

// V0.8.2 (17.3) : boulon au dos de la boîte de Rasput du Hub 0. Objet interactif (contour blanc) seulement pour qui a sélectionné la
// Clef à Molette ; cliqué, il saute (son Boulon, un peu plus aigu pour le second) et tombe au sol (Chaine_Brise). État tenu par l'hôte.
public class HubBolt : Interactable
{
    // Modèle : longueur totale, et part enfoncée dans la boîte (seuls la tête et son épaulement dépassent).
    const float ModelLength = 0.11f, Buried = 0.6f;
    const float HeadSize = 0.09f, HeadDepth = 0.035f, WasherSize = 0.12f, Gravity = 9.81f, Rest = 0.05f;
    // V0.8.5 (Note 03) : boulons 75 % plus gros.
    const float Scale = 1.75f;

    int index;
    bool removed;
    Vector3 homePos, restPos, velocity;
    Quaternion homeRot, restRot;
    float flying = -1f;

    public static HubBolt Create(Transform box, int index, Vector3 backPoint)
    {
        var go = new GameObject("Boulon" + (index + 1));
        go.transform.SetParent(box, false);
        go.transform.localPosition = backPoint;
        // Tourné vers l'arrière de la boîte (-Z).
        go.transform.localRotation = Quaternion.LookRotation(Vector3.back);
        go.transform.localScale = Vector3.one * Scale;
        var bolt = go.AddComponent<HubBolt>();
        bolt.index = index;
        // Modèle Meshy (Note 04) : debout, tête en haut ; couché vers l'extérieur de la boîte, le filetage enfoncé dans le bois.
        var model = GameArt.SpawnModel("Boulon", go.transform, ModelLength);
        if (model != null)
        {
            model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            model.transform.localPosition = Vector3.back * (ModelLength * Buried);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        }
        else
        {
            // Sans le modèle : une tête hexagonale sur sa rondelle (le corps fileté est dans la boîte).
            Material steel = GameArt.Lit("BoulonAcier", new Color(0.62f, 0.6f, 0.56f), GameArt.Noise("rust", 64, 0.75f, 0.3f, 9), 0.6f);
            var washer = GameArt.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0f, 0.003f), new Vector3(WasherSize, 0.003f, WasherSize), steel);
            washer.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var head = GameArt.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0f, 0.006f + HeadDepth * 0.5f), new Vector3(HeadSize, HeadDepth * 0.5f, HeadSize), steel);
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var shaft = GameArt.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0f, -0.03f), new Vector3(0.03f, 0.03f, 0.03f), steel);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        }
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bolt.FitTrigger(new Vector3(0.14f, 0.14f, 0.08f));
        bolt.homePos = go.transform.localPosition;
        bolt.homeRot = go.transform.localRotation;
        // Au sol, derrière la boîte, couché.
        bolt.restPos = new Vector3(backPoint.x * 1.6f + (index == 0 ? -0.1f : 0.15f), Rest * Scale, backPoint.z - 0.55f - 0.2f * index);
        bolt.restRot = Quaternion.Euler(0f, 40f + 70f * index, 0f);
        return bolt;
    }

    public override bool CanInteract => !removed && GameSession.Instance != null && GameSession.Instance.SelectedItem == ItemType.ClefMolette;
    // Note 10 (18) : aucun texte d'information.
    public override string Prompt => "";
    public override void Interact() => GameSession.Instance.RemoveBolt(index);

    public void SetRemoved(bool value, bool animate, float pitch)
    {
        if (value && !removed && animate)
        {
            GameAudio.Play3D("boulon", transform.position, 1f, 20f, 0f, pitch);
            flying = 0f;
            velocity = transform.parent.rotation * new Vector3(Random.Range(-0.3f, 0.3f), 2.2f, -1.4f);
        }
        removed = value;
        if (!value)
        {
            flying = -1f;
            transform.localPosition = homePos;
            transform.localRotation = homeRot;
        }
        else if (!animate)
        {
            flying = -1f;
            transform.localPosition = restPos;
            transform.localRotation = restRot;
        }
        UpdateOutline();
    }

    void Update()
    {
        if (flying < 0f) return;
        flying += Time.deltaTime;
        velocity += Vector3.down * Gravity * Time.deltaTime;
        Vector3 p = transform.position + velocity * Time.deltaTime;
        transform.Rotate(720f * Time.deltaTime, 400f * Time.deltaTime, 0f, Space.Self);
        float floor = transform.parent.position.y + Rest;
        if (p.y <= floor && velocity.y < 0f)
        {
            // Au sol : il reste où il est tombé, couché.
            p.y = floor;
            transform.position = p;
            transform.localRotation = restRot;
            restPos = transform.localPosition;
            flying = -1f;
            GameAudio.Play3D("roi_chain_break", p, 0.55f, 15f, 0f, Random.Range(1f, 1.2f));
            return;
        }
        transform.position = p;
    }
}
