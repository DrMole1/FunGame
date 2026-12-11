using System.Collections.Generic;
using UnityEngine;

// V0.7.32 : secret du chien (17.7), Cauchemars attirés par la Cloche d'Alerte (8.18), Balises brisées par un joueur projeté (8.19).
// L'état du chien voyage avec celui de l'écran de la Control Room (message G, entiers en centimètres séparés par des points). Seul
// message nouveau, envoyé une fois : XV (joueur -> hôte : il a vu le chien). Aucun coût réseau notable.
public partial class GameSession
{
    const int DogNone = 0, DogArmed = 1, DogPresent = 2, DogFound = 3;
    int dogState, dogArmedRound;
    Vector3 dogPos, dogTextPos;
    float dogYaw, dogTextYaw;
    GameObject dogObject, dogText;
    // V0.8 : l'œil (caméra de la zone 4) devant le chien, braqué sur lui tant qu'il est là.
    Transform dogEye;
    // Point visé : le milieu de la tête et du haut du corps (le chien mesure 1,8 m).
    const float DogFrameHeight = 1.35f;
    int dogShown;
    float dogTimer, dogSentAt = -10f;

    static string Cm(float v) => Mathf.RoundToInt(v * 100f).ToString();

    string DogField => string.Join(".", dogState.ToString(), Cm(dogPos.x), Cm(dogPos.y), Cm(dogPos.z), Cm(dogYaw),
        Cm(dogTextPos.x), Cm(dogTextPos.y), Cm(dogTextPos.z), Cm(dogTextYaw));

    void ApplyDogField(string[] p, int at)
    {
        if (p.Length < at + 9) return;
        float V(int k) => NetworkGame.I(p[at + k]) / 100f;
        dogState = NetworkGame.I(p[at]);
        dogPos = new Vector3(V(1), V(2), V(3));
        dogYaw = V(4);
        dogTextPos = new Vector3(V(5), V(6), V(7));
        dogTextYaw = V(8);
    }

    void ResetV732()
    {
        dogState = DogNone;
        dogPos = dogTextPos = Vector3.zero;
        dogYaw = dogTextYaw = 0f;
        hurled.Clear();
        ClearDogObjects();
    }

    void ClearDogObjects()
    {
        ReleaseDogEye();
        if (dogObject != null) Destroy(dogObject);
        if (dogText != null) Destroy(dogText);
        dogObject = dogText = null;
        dogShown = DogNone;
    }

    void OnPasswordFound(bool host)
    {
        if (!host || dogState != DogNone) return;
        dogState = DogArmed;
        dogArmedRound = round;
        BroadcastState();
    }

    void UpdateV732()
    {
        if (net.IsHost)
        {
            UpdateHurled();
            if (dogState == DogArmed && phase == Phase.Running && round > dogArmedRound)
            {
                dogTimer -= Time.deltaTime;
                if (dogTimer <= 0f)
                {
                    dogTimer = 2f;
                    if (PlaceDog())
                    {
                        dogState = DogPresent;
                        BroadcastState();
                    }
                }
            }
        }
        ShowDog();
        // L'écran de la Control Room peut changer de caméras : celle du chien reste braquée sur lui.
        if (dogState == DogPresent && dogEye != null && ControlScreen.Current != null && ControlScreen.Current.AimedEye != dogEye) AimDogFeed();
        if (dogState != DogPresent || status.Dead || Time.time - dogSentAt < 3f) return;
        Camera cam = Camera.main;
        if (cam == null || player == null || WorldBuilder.IsInHub(player.transform.position)
            || WorldBuilder.ZoneAt(player.transform.position) != GameRules.SecretDogZone) return;
        float range = cam.farClipPlane;
        if (!EasterEggs.Seen(cam, dogPos + Vector3.up * 1.5f, range) && !EasterEggs.Seen(cam, dogPos + Vector3.up * 0.9f, range)) return;
        dogSentAt = Time.time;
        CameraStatic.Play(GameRules.SecretDogBlur);
        net.ToHost("XV");
    }

    bool HandleV732Message(string from, string[] f, bool host)
    {
        if (f[0] != "XV") return false;
        if (host && dogState == DogPresent)
        {
            dogState = DogFound;
            AddDropped(ItemType.CarteMagnetique2, dogPos + Vector3.up * 0.05f, -1);
            BroadcastState();
        }
        return true;
    }

    // Le chien disparu, la vue de l'écran de contrôle se brouille 2 s.
    void ShowDog()
    {
        if (dogShown == dogState) return;
        bool wasThere = dogShown == DogPresent;
        if (dogState == DogPresent)
        {
            ClearDogObjects();
            // V0.8 : la caméra devant lui se tourne vers sa tête et le haut de son corps, et ne le quitte plus.
            // V0.7.33 (Note 02) : il lève ou baisse la tête pour regarder l'objectif droit dans les yeux.
            Vector3? lens = null;
            if (FindDogEye(out dogEye))
            {
                Vector3 aim = dogPos + Vector3.up * DogFrameHeight;
                dogEye.GetComponent<Eye>().FixOn(aim);
                lens = ControlScreen.Lens(dogEye, aim - dogEye.position);
                AimDogFeed();
            }
            dogObject = SecretDog.Create(dogPos, dogYaw, lens);
        }
        else if (dogState == DogFound)
        {
            ClearDogObjects();
            if (wasThere && ControlScreen.Current != null && controlFeedZone == GameRules.SecretDogZone)
                ControlScreen.Current.BlurNear(dogPos, GameRules.SecretDogBlur);
            dogText = SecretDog.CreateText(dogTextPos, dogTextYaw);
        }
        else ClearDogObjects();
        dogShown = dogState;
    }

    // ---------- Hôte : place du chien ----------

    bool PlaceDog()
    {
        WorldBuilder.ZoneRefs zone = null;
        foreach (var z in zones) if (z.index == GameRules.SecretDogZone && z.root != null && z.root.activeInHierarchy) zone = z;
        if (zone == null) return false;
        if (!zone.nav.Ready) zone.nav.BuildAll();
        if (!zone.nav.Ready) return false;
        // Les caméras de l'écran (6 yeux) dans un ordre au hasard.
        var eyes = ChooseFeedEyes(zone.root.GetComponentsInChildren<Eye>(true), GameRules.SecretDogZone);
        var rnd = new System.Random();
        Shuffle(eyes, rnd);
        var clutter = SmallDecor(zone.root);
        // V0.8 (Note 01) : tous les yeux de la scène (ceux d'une zone voisine ou d'une structure compris), testés à part.
        var allEyes = Object.FindObjectsByType<Eye>(FindObjectsSortMode.None);
        // V0.7.33 (Note 02) : à 1 m de l'objectif. D'abord bien cadré (caméra basse, chien proche du centre), puis entier dans le
        // champ, puis au moins la tête ; enfin, à défaut, n'importe quelle caméra qui le voit (le secret reste toujours possible).
        for (int pass = 0; pass < 4; pass++)
        foreach (var eye in eyes)
            {
                float d = GameRules.SecretDogDistance;
                Vector3 cam = eye.position + eye.forward * (0.45f * eye.lossyScale.x);
                Vector3 flat = new Vector3(eye.forward.x, 0f, eye.forward.z);
                if (flat.sqrMagnitude < 0.2f) continue;
                Vector3 p = cam + flat.normalized * d;
                if (!Physics.Raycast(p, Vector3.down, out RaycastHit floor, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.9f) continue;
                p = floor.point;
                Vector3 head = p + Vector3.up * 1.5f;
                if (Vector3.Distance(cam, head) > GameRules.SecretDogMaxDistance || Vector3.Distance(eye.position, p) > GameRules.SecretDogMaxDistance) continue;
                int node = zone.nav.NodeAt(p);
                if (node < 0 || Vector3.Distance(zone.nav.Position(node), p) > 0.6f || WorldBuilder.IsInHub(p)) continue;
                // Tout entier dans le champ de la caméra, sans rien devant.
                if (pass == 0 && (Vector3.Angle(eye.forward, head - cam) > 14f || Mathf.Abs(head.y - cam.y) > 1.6f)) continue;
                if (pass < 3 && (Vector3.Angle(eye.forward, head - cam) > (pass < 2 ? 30f : 35f) || pass < 2 && Vector3.Angle(eye.forward, p + Vector3.up * 0.3f - cam) > 36f)) continue;
                if (Physics.Linecast(cam, head, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(p + Vector3.up * 0.8f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!FindTextWall(p, clutter, allEyes, out Vector3 wall, out float yaw)) continue;
                dogPos = p;
                dogYaw = Quaternion.LookRotation(-flat).eulerAngles.y;
                dogTextPos = wall;
                dogTextYaw = yaw;
                return true;
            }
        return false;
    }

    void AimDogFeed()
    {
        if (dogEye != null && ControlScreen.Current != null) ControlScreen.Current.AimFeed(dogEye, dogPos + Vector3.up * DogFrameHeight);
    }

    void ReleaseDogEye()
    {
        if (dogEye != null)
        {
            var e = dogEye.GetComponent<Eye>();
            if (e != null) e.FixOn(null);
            if (ControlScreen.Current != null && ControlScreen.Current.AimedEye == dogEye) ControlScreen.Current.ReleaseAim();
        }
        dogEye = null;
    }

    // Caméra que fixe le chien : celle de la zone 4 qui se trouve devant lui, à 1 m (chez chacun, d'après sa place).
    bool FindDogEye(out Transform eyeOut)
    {
        eyeOut = null;
        WorldBuilder.ZoneRefs zone = null;
        foreach (var z in zones) if (z.index == GameRules.SecretDogZone && z.root != null) zone = z;
        if (zone == null) return false;
        Vector3 ahead = dogPos + Quaternion.Euler(0f, dogYaw, 0f) * Vector3.forward * GameRules.SecretDogDistance;
        float best = 1.5f;
        bool found = false;
        foreach (var eye in zone.root.GetComponentsInChildren<Eye>(true))
        {
            Transform t = eye.transform;
            Vector3 cam = t.position + t.forward * (0.45f * t.lossyScale.x);
            float d = new Vector2(cam.x - ahead.x, cam.z - ahead.z).magnitude;
            if (d >= best) continue;
            best = d;
            eyeOut = t;
            found = true;
        }
        return found;
    }

    // Mur plat le plus proche (texte de 1,6 m sur 1 m), à moins de 8 m du chien.
    // V0.7.34 : rien devant le texte ni sur lui : ni œil (caméra) ni son blanc, ni colonne, pilier ou objet (avec ou sans collision).
    // V0.8 (Note 01) : le texte ne touche jamais un œil. S'il en touche un, il glisse à côté sur le même mur (jusqu'à 2,4 m de part et
    // d'autre), toujours contre le mur ; sinon ce mur est écarté.
    static readonly float[] TextSlides = { 0f, 0.6f, -0.6f, 1.2f, -1.2f, 1.8f, -1.8f, 2.4f, -2.4f };

    static bool FindTextWall(Vector3 p, List<Bounds> clutter, Eye[] eyes, out Vector3 at, out float yaw)
    {
        at = p;
        yaw = 0f;
        float best = 8f;
        Vector3 from = p + Vector3.up * 1.5f;
        for (int k = 0; k < 24; k++)
        {
            Vector3 dir = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
            if (!Physics.Raycast(from, dir, out RaycastHit hit, best, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.05f) continue;
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized, side = Vector3.Cross(Vector3.up, n);
            foreach (float slide in TextSlides)
            {
                Vector3 spot = hit.point + side * slide;
                if (!FlatWall(spot, n, side) || TextBlocked(spot, n, clutter) || TouchesEye(spot, n, side, eyes)) continue;
                best = hit.distance;
                at = spot + n * 0.015f;
                yaw = Quaternion.LookRotation(-n).eulerAngles.y;
                break;
            }
        }
        return best < 8f;
    }

    // Le mur est plan sous toute l'image (et un peu autour).
    static bool FlatWall(Vector3 spot, Vector3 n, Vector3 side)
    {
        for (int i = -3; i <= 3; i++)
            for (int j = -2; j <= 2; j++)
            {
                Vector3 o = spot + n * 0.25f + side * (i * 0.3f) + Vector3.up * (j * 0.28f);
                if (!Physics.Raycast(o, -n, out RaycastHit h, 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.distance - 0.25f) >= 0.04f)
                    return false;
            }
        return true;
    }

    // Un œil (son orbite comprise, avec 30 cm de marge) entre-t-il dans le rectangle de l'image posée sur le mur ?
    const float EyeMargin = 0.3f;

    static bool TouchesEye(Vector3 spot, Vector3 n, Vector3 side, Eye[] eyes)
    {
        float halfW = SecretDog.TextWidth * 0.5f, halfH = SecretDog.TextWidth / 1.68f * 0.5f;
        foreach (var eye in eyes)
        {
            if (eye == null || !eye.gameObject.activeInHierarchy) continue;
            Vector3 d = eye.transform.position - spot;
            float r = 0.7f * eye.transform.lossyScale.x + EyeMargin;
            float depth = Vector3.Dot(d, n);
            if (depth < -0.6f || depth > 1.2f) continue;
            if (Mathf.Abs(Vector3.Dot(d, side)) < halfW + r && Mathf.Abs(d.y) < halfH + r) return true;
        }
        return false;
    }

    // Espace devant le texte (un peu plus large que l'image, jusqu'à TextClearDepth du mur) : aucune collision, et aucun petit
    // décor sans collision (les yeux n'en ont pas) dont la boîte y entre ou touche le mur sous le texte.
    const float TextClearHalfWidth = 1.2f, TextClearHalfHeight = 0.85f, TextClearDepth = 1.2f;

    static bool TextBlocked(Vector3 wallPoint, Vector3 n, List<Bounds> clutter)
    {
        Quaternion rot = Quaternion.LookRotation(n);
        Vector3 half = new Vector3(TextClearHalfWidth, TextClearHalfHeight, TextClearDepth * 0.5f);
        // Collisions : la boîte commence à 3 cm du mur (le mur lui-même n'y entre pas).
        Vector3 c = wallPoint + n * (0.03f + TextClearDepth * 0.5f);
        if (Physics.CheckBox(c, new Vector3(half.x, half.y, half.z - 0.015f), rot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
        // Décor : la boîte part du mur même (un œil y est à moitié enfoncé).
        Vector3 c2 = wallPoint + n * (TextClearDepth * 0.5f - 0.05f);
        Vector3 ax = rot * Vector3.right, ay = Vector3.up, az = n;
        foreach (var b in clutter)
        {
            Vector3 d = b.center - c2, e = b.extents;
            // Axes du panneau...
            if (Mathf.Abs(Vector3.Dot(d, ax)) > half.x + Mathf.Abs(ax.x) * e.x + Mathf.Abs(ax.z) * e.z) continue;
            if (Mathf.Abs(d.y) > half.y + e.y) continue;
            if (Mathf.Abs(Vector3.Dot(d, az)) > half.z + 0.05f + Mathf.Abs(az.x) * e.x + Mathf.Abs(az.z) * e.z) continue;
            // ... et axes du monde.
            Vector3 w = new Vector3(Mathf.Abs(ax.x) * half.x + Mathf.Abs(az.x) * (half.z + 0.05f), half.y, Mathf.Abs(ax.z) * half.x + Mathf.Abs(az.z) * (half.z + 0.05f));
            if (Mathf.Abs(d.x) > w.x + e.x || Mathf.Abs(d.z) > w.z + e.z) continue;
            return true;
        }
        return false;
    }

    // Petits éléments de décor de la zone (les grands maillages fusionnés des murs, sols et plafonds sont écartés).
    static List<Bounds> SmallDecor(GameObject root)
    {
        var list = new List<Bounds>();
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            // V0.8.6 : le petit décor fusionné compte toujours, d'après ses objets d'origine (cachés) ; pas les maillages fusionnés.
            if (!(r.enabled || WorldBuilder.IsMergedSource(r)) || r is ParticleSystemRenderer || r.name == WorldBuilder.MergedName) continue;
            // Avec sa propre collision : vu par Physics.CheckBox (qui épargne le mur portant le texte).
            var col = r.GetComponent<Collider>();
            if (col != null && col.enabled && !col.isTrigger) continue;
            Bounds b = r.bounds;
            if (b.size.x > 3f || b.size.z > 3f || b.size.y > 4f) continue;
            list.Add(b);
        }
        return list;
    }

    // ---------- Cloches Améliorées (hôte) ----------

    public void LureNightmares(Entity entity, float range, float seconds)
    {
        foreach (var e in entities.Values)
            if (e != null && e.Nightmare && e.Zone == entity.Zone && Vector3.Distance(e.transform.position, entity.transform.position) < range)
                e.Lure(entity.transform.position, seconds);
    }

    readonly Dictionary<string, float> hurled = new Dictionary<string, float>();
    readonly List<string> hurledDone = new List<string>();

    readonly Dictionary<string, Vector3> hurledFrom = new Dictionary<string, Vector3>();

    public void Hurled(string targetId)
    {
        hurled[targetId] = Time.time + GameRules.CombatHurlTime;
        hurledFrom.Remove(targetId);
    }

    // Projeté par la Cloche de Combat, le joueur brise la Balise qu'il heurte (pas les Canons, ni les Balises des Hubs).
    void UpdateHurled()
    {
        if (hurled.Count == 0) return;
        hurledDone.Clear();
        foreach (var kv in hurled)
        {
            if (Time.time > kv.Value) { hurledDone.Add(kv.Key); continue; }
            foreach (var p in PlayerPresence.All)
            {
                if (p == null || p.PlayerId != kv.Key) continue;
                // Tout le trajet parcouru depuis la dernière image : à cette vitesse, il pourrait sauter par-dessus une Balise.
                Vector3 to = p.Position, start = hurledFrom.TryGetValue(kv.Key, out Vector3 last) ? last : to;
                hurledFrom[kv.Key] = to;
                Vector2 way = new Vector2(to.x - start.x, to.z - start.z);
                foreach (var b in new List<Beacon>(beacons.Placed))
                {
                    if (b == null || b.IsHub || b.Kind != DeviceKind.Beacon) continue;
                    Vector3 d = b.transform.position - start;
                    Vector2 flat = new Vector2(d.x, d.z);
                    float k = way.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(flat, way) / way.sqrMagnitude) : 0f;
                    if ((flat - way * k).magnitude > GameRules.CombatHurlReach || Mathf.Abs(b.transform.position.y - Mathf.Lerp(start.y, to.y, k)) > 1.6f || !beaconMessages.Remove(b.Id)) continue;
                    net.ToAll("BZ|" + b.Id);
                }
            }
        }
        foreach (string id in hurledDone) hurled.Remove(id);
    }
}
