using System.Collections.Generic;
using UnityEngine;

// Canon (GDD 7.5, V0.4.6). V0.7.30 : plus relié aux Balises, utilisable dès qu'il est posé ; il ne se ramasse plus ; détruit par
// les explosions et les Jetons Noirs (le joueur qui est dedans en ressort). Un joueur à moins d'1 m d'un Canon rentre dedans (s'il est libre, V0.5) : caméra forcée
// à la première personne, légèrement zoomée, viseur en rond blanc, inventaire caché ; le fût suit sa visée. Sauter ou bouger
// le fait sortir ; il y est invincible et aucune entité ne peut le prendre pour cible (V0.5). Un clic gauche le projette en boulet de canon, en légère cloche, vers son
// curseur : il ne peut plus rien faire, la caméra fixe son point d'arrivée, il est invincible. Les joueurs percutés sont
// repoussés sans dégâts ; les entités percutées meurent et réapparaissent ailleurs 1 min 30 plus tard. V0.6.13 : un Cauchemar
// ou une Sanction percuté meurt dans une explosion, ses membres volent en éclats et disparaissent 10 secondes plus tard (sans
// tache de sang) ; les autres entités meurent simplement. À l'impact, il retrouve son état normal.
// Messages : CE|canon -> CI|canon / CR|canon (entrer, accepté ou refusé), CX|canon (sortir), CF|canon|cap (tir, à tous),
// CK|entité -> EX|x|y|z|entité|éclats (entité percutée : 1 = explosion et membres en éclats, 0 = mort simple, 2 = explosion seule), CP|joueur|dx|dz -> KB|dx|dz (joueur percuté, repoussé).
public partial class GameSession
{
    // V0.7.13 (Note 14) : le boulet est plus lourd, il retombe plus vite (gravité 6 -> 9).
    const float CannonSpeed = 22f, CannonGravity = 9f, CannonRadius = 0.3f, CannonMaxFlight = 6f;
    const float CannonHitRadius = 1.3f, CannonKnockback = 9f;
    public const float CannonRespawnDelay = 90f;

    enum CannonState { None, Entering, Inside, Flying }
    static CannonState cannonState;
    // Dans le Canon (personnage caché) ; projeté en boulet de canon.
    public static bool InCannon => cannonState == CannonState.Inside || cannonState == CannonState.Entering;
    public static bool CannonFlying => cannonState == CannonState.Flying;

    Beacon cannon;
    float cannonEnterAt;
    // Sorti d'un Canon : aucun Canon ne l'accueille de nouveau avant 1,5 seconde.
    const float CannonReentryDelay = 1.5f;
    float cannonLeftAt = -10f;
    // Les touches de déplacement encore enfoncées à l'entrée ne le font pas ressortir : il faut d'abord les relâcher.
    bool cannonMoveArmed;
    readonly List<Vector3> flightPath = new List<Vector3>();
    float flightClock;
    Vector3 flightGoal;
    readonly HashSet<string> flightKnocked = new HashSet<string>();
    readonly HashSet<int> flightSmashed = new HashSet<int>();
    GameObject localCannonBall;

    // Hôte : joueur dans chaque Canon ; entités percutées à faire réapparaître.
    readonly Dictionary<int, string> cannonOccupants = new Dictionary<int, string>();
    readonly List<(EntityKind kind, int zone, float at, int round)> respawns = new List<(EntityKind, int, float, int)>();

    bool CannonOccupied(int id) =>
        cannonOccupants.TryGetValue(id, out string who) && who.Length > 0 && (who == net.MyId || net.Roster.ContainsKey(who));

    // Boulet de canon cartoon (modèle Meshy), centré sur le personnage.
    public static GameObject BuildCannonBall(Transform parent)
    {
        var ball = new GameObject("BouletDeCanon");
        ball.transform.SetParent(parent, false);
        var holder = new GameObject("Modele").transform;
        holder.SetParent(ball.transform, false);
        holder.localPosition = Vector3.down * 0.35f;
        if (GameArt.SpawnModel("Boulet", holder, 0.7f) == null)
            GameArt.Prim(PrimitiveType.Sphere, ball.transform, Vector3.zero, Vector3.one * 0.7f, GameArt.Lit("Boulet", new Color(0.08f, 0.08f, 0.09f), null, 0.8f));
        foreach (var c in ball.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        ball.AddComponent<Spinner>();
        ball.SetActive(false);
        return ball;
    }

    // Le boulet tourne sur lui-même en vol.
    class Spinner : MonoBehaviour
    {
        void Update() => transform.Rotate(new Vector3(540f, 0f, 120f) * Time.deltaTime, Space.Self);
    }

    void UpdateCannon()
    {
        if (net.IsHost) UpdateRespawns();
        switch (cannonState)
        {
            case CannonState.None:
                TryEnterCannon();
                break;
            case CannonState.Entering:
                // Sans réponse de l'hôte, on abandonne.
                if (Time.time - cannonEnterAt > 2f || status.Dead) cannonState = CannonState.None;
                break;
            case CannonState.Inside:
                UpdateInsideCannon();
                break;
            case CannonState.Flying:
                UpdateFlight();
                break;
        }
        // Dans un Canon ou dans sa niche : aucune entité ne peut le prendre pour cible.
        presence.InCannon = Hidden;
    }

    // Note 01 du 7.5 (V0.5) : plus besoin de sauter dessus, il suffit d'être à moins d'1 m du Canon (du bord de son
    // corps, compté depuis l'axe du fût) ; on demande alors à l'hôte d'y entrer.
    void TryEnterCannon()
    {
        if (status.Dead || PlayerController.InputLocked || InKennel || localDig >= 0 || Time.time - cannonLeftAt < CannonReentryDelay) return;
        foreach (var b in beacons.Placed)
        {
            if (b == null || b.Kind != DeviceKind.Canon || !NearCannon(b)) continue;
            cannon = b;
            cannonState = CannonState.Entering;
            cannonEnterAt = Time.time;
            net.ToHost("CE|" + b.Id);
            return;
        }
    }

    bool NearCannon(Beacon b)
    {
        Vector3 d = player.transform.position + Vector3.down * 0.9f - b.transform.position;
        return d.y > -1.2f && d.y < Beacon.CanonHeight + 1.2f
            && new Vector2(d.x, d.z).magnitude < GameRules.DeviceRange + CannonBodyRadius;
    }

    // Demi-largeur approximative du corps du Canon, vu de dessus.
    const float CannonBodyRadius = 0.6f;

    void EnterCannon()
    {
        if (cannon == null || status.Dead) { cannonState = CannonState.None; return; }
        cannonState = CannonState.Inside;
        cannonMoveArmed = false;
        player.SetFrozen(true);
        player.Teleport(cannon.transform.position + Vector3.up * Beacon.CanonBarrel, OrbitCamera.Yaw);
        avatar.SetHidden(true);
        hud.SetCannonMode(true);
        OrbitCamera.CannonEye = cannon.Muzzle + Vector3.up * 0.35f;
        GameAudio.Play3D("pop", cannon.transform.position, 0.8f, 15f, 0.1f, 0.6f);
        // V0.8.8 (14) : son Canon_Charge en entrant dans le Canon, chez ce joueur seulement.
        GameAudio.Play2D("cannon_charge", 1f);
    }

    // V0.8.8 (14) : Canon_Charge rejoué plus grave quand le joueur sort du Canon sans tirer (saut, déplacement).
    const float CannonChargeExitPitch = 0.75f;

    void UpdateInsideCannon()
    {
        if (status.Dead) { LeaveCannon(false); return; }
        if (cannon == null) { LeaveCannon(true); return; }
        cannon.AimCanon(OrbitCamera.Yaw);
        // Sauter ou bouger : il sort du Canon.
        if (!player.WantsToMove) cannonMoveArmed = true;
        else if (cannonMoveArmed) { GameAudio.Play2D("cannon_charge", 1f, 0f, CannonChargeExitPitch); LeaveCannon(true); return; }
        bool click = Controls.Pressed(GameAction.Interact);
        if (!click) return;
        Fire();
    }

    // Sortie du Canon : à côté de lui (vivant), ou sur place (mort).
    void LeaveCannon(bool alive)
    {
        if (cannon != null) net.ToHost("CX|" + cannon.Id);
        cannonState = CannonState.None;
        OrbitCamera.CannonEye = null;
        hud.SetCannonMode(false);
        avatar.SetHidden(false);
        if (!alive) { cannon = null; return; }
        cannonLeftAt = Time.time;
        player.SetFrozen(false);
        if (cannon != null)
        {
            Vector3 back = Quaternion.Euler(0f, OrbitCamera.Yaw, 0f) * Vector3.back;
            player.Teleport(cannon.transform.position + back * (Beacon.CanonHalfLength + 0.6f) + Vector3.up * 1f, OrbitCamera.Yaw);
        }
        cannon = null;
    }

    // Tir : trajectoire calculée d'avance (légère cloche, jusqu'au premier obstacle), puis le vol.
    void Fire()
    {
        Camera cam = Camera.main;
        Vector3 dir = cam != null ? cam.transform.forward : Quaternion.Euler(0f, OrbitCamera.Yaw, 0f) * Vector3.forward;
        Vector3 start = cannon.Muzzle + dir * (Beacon.CanonHalfLength + 0.1f);
        ComputeFlight(start, dir * CannonSpeed);
        net.ToAll("CF|" + cannon.Id + "|" + NetworkGame.F(OrbitCamera.Yaw));
        net.ToHost("CX|" + cannon.Id);
        cannon = null;
        OrbitCamera.CannonEye = null;
        OrbitCamera.FlightLook = flightGoal;
        OrbitCamera.Shake(1f);
        cannonState = CannonState.Flying;
        flightClock = 0f;
        flightKnocked.Clear();
        flightSmashed.Clear();
        if (localCannonBall == null) localCannonBall = BuildCannonBall(player.transform);
        localCannonBall.SetActive(true);
        player.Teleport(start, OrbitCamera.Yaw);
    }

    void ComputeFlight(Vector3 start, Vector3 velocity)
    {
        flightPath.Clear();
        flightPath.Add(start);
        Vector3 p = start;
        const float dt = 0.02f;
        for (float t = 0f; t < CannonMaxFlight; t += dt)
        {
            Vector3 next = p + velocity * dt;
            velocity += Vector3.down * CannonGravity * dt;
            Vector3 step = next - p;
            if (WorldHit(p, step, out RaycastHit hit))
            {
                flightPath.Add(hit.point + hit.normal * (CannonRadius + 0.15f));
                break;
            }
            flightPath.Add(next);
            p = next;
        }
        flightGoal = flightPath[flightPath.Count - 1];
    }

    // Premier obstacle du décor sur le trajet (les joueurs et les entités ne l'arrêtent pas : ils sont percutés).
    static bool WorldHit(Vector3 from, Vector3 step, out RaycastHit best)
    {
        best = default;
        float bestDist = float.MaxValue;
        foreach (var h in Physics.SphereCastAll(from, CannonRadius, step.normalized, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<RemotePlayer>() != null || h.collider.GetComponentInParent<Entity>() != null) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.distance < bestDist) { bestDist = h.distance; best = h; }
        }
        return bestDist < float.MaxValue;
    }

    void UpdateFlight()
    {
        flightClock += Time.deltaTime;
        float f = flightClock / 0.02f;
        int i = Mathf.FloorToInt(f);
        if (i >= flightPath.Count - 1)
        {
            Land();
            return;
        }
        Vector3 pos = Vector3.Lerp(flightPath[i], flightPath[i + 1], f - i);
        player.Teleport(pos, player.transform.eulerAngles.y);
        CheckFlightHits(pos);
    }

    // Joueurs repoussés, entités pulvérisées, une seule fois chacun par vol.
    void CheckFlightHits(Vector3 pos)
    {
        foreach (var kv in net.Remotes)
        {
            var rp = kv.Value;
            if (rp == null || rp.Dead || flightKnocked.Contains(kv.Key)) continue;
            if (Vector3.Distance(rp.transform.position, pos) > CannonHitRadius) continue;
            flightKnocked.Add(kv.Key);
            Vector3 away = rp.transform.position - pos;
            net.ToHost("CP|" + kv.Key + "|" + NetworkGame.F(away.x) + "|" + NetworkGame.F(away.z));
        }
        // Copie : chez l'hôte, l'entité percutée est retirée aussitôt (CK traité sur place).
        foreach (var e in new List<Entity>(entities.Values))
        {
            if (e == null || flightSmashed.Contains(e.Id)) continue;
            Vector3 c = e.transform.position + Vector3.up * e.ChestHeight * 0.6f;
            if (Vector3.Distance(c, pos) > CannonHitRadius + 0.3f) continue;
            flightSmashed.Add(e.Id);
            net.ToHost("CK|" + e.Id);
        }
    }

    // Impact : le joueur retrouve son état normal, là où le boulet s'est arrêté (V0.7.30 : plus posé directement au sol). Contre
    // un mur en hauteur, il réapparaît à cette hauteur, contre le mur, puis tombe avec la gravité (dégâts de chute habituels).
    // Le corps (0,95 m sous et au-dessus de son centre) ne doit entrer ni dans le sol ni dans un plafond.
    const float BodyHalfHeight = 0.95f;
    const float CannonArriveRange = 35f;

    void Land()
    {
        cannonState = CannonState.None;
        OrbitCamera.FlightLook = null;
        OrbitCamera.Shake(0.6f);
        if (localCannonBall != null) localCannonBall.SetActive(false);
        Vector3 at = flightGoal;
        // V0.8.8 (14) : Canon_Arrive quand le boulet heurte une surface, spatialisé, entendu de tous (CA aux autres).
        GameAudio.Play3D("cannon_arrive", at, 1f, CannonArriveRange, 0.05f);
        net.ToAll("CA|" + NetworkGame.F(at.x) + "|" + NetworkGame.F(at.y) + "|" + NetworkGame.F(at.z));
        Fx.Burst(at, Fx.Dirt, 18, 4f, 0.1f);
        Vector3 center = at;
        if (Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, BodyHalfHeight + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            center.y = ground.point.y + BodyHalfHeight;
        else if (Physics.Raycast(at, Vector3.up, out RaycastHit ceiling, BodyHalfHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            center.y = ceiling.point.y - BodyHalfHeight;
        player.SetFrozen(false);
        player.Teleport(center, player.transform.eulerAngles.y);
        avatar.SetHidden(false);
        hud.SetCannonMode(false);
    }

    // ---------- Hôte ----------

    void UpdateRespawns()
    {
        for (int i = respawns.Count - 1; i >= 0; i--)
        {
            var r = respawns[i];
            // V0.6.13 : elle réapparaît même si la manche a changé entre-temps.
            if (phase != Phase.Running || r.zone > zones.Count) { respawns.RemoveAt(i); continue; }
            if (Time.time < r.at) continue;
            respawns.RemoveAt(i);
            var rnd = new System.Random(seed + nextEntityId * 131 + Mathf.RoundToInt(Time.time * 10f));
            SpawnKind(r.kind, r.zone, rnd);
        }
    }

    void SpawnKind(EntityKind kind, int zone, System.Random rnd)
    {
        float clearance = GameRules.EntitySpawnClearance;
        switch (kind)
        {
            case EntityKind.Reine: SpawnAt<Reine>(zone, rnd, clearance); break;
            case EntityKind.Tour: SpawnAt<Tour>(zone, rnd, clearance); break;
            case EntityKind.Pion: SpawnAt<Pion>(zone, rnd, clearance); break;
            case EntityKind.Cloche: SpawnAt<Cloche>(zone, rnd, clearance); break;
            case EntityKind.ClocheAilee: SpawnAt<ClocheAilee>(zone, rnd, clearance); break;
            case EntityKind.ClocheRessort: SpawnAt<ClocheRessort>(zone, rnd, clearance); break;
            case EntityKind.ClocheAlerte: SpawnAt<ClocheAlerte>(zone, rnd, clearance); break;
            case EntityKind.ClocheCombat: SpawnAt<ClocheCombat>(zone, rnd, clearance); break;
            case EntityKind.Fou: SpawnAt<Fou>(zone, rnd, clearance); break;
            case EntityKind.Roi: SpawnAt<Roi>(zone, rnd, clearance); break;
            case EntityKind.Cavalier: SpawnAt<Cavalier>(zone, rnd, clearance); break;
        }
    }

    // Une entité percutée par un boulet meurt (un Cauchemar ou une Sanction en explosant) ; elle réapparaîtra ailleurs 1 min 30
    // plus tard.
    void SmashEntity(int id)
    {
        if (!entities.TryGetValue(id, out var e) || e == null) return;
        Vector3 pos = e.transform.position;
        int zone = Mathf.Max(1, e.Zone);
        bool shatter = e.Nightmare || e.Kind == EntityKind.TeteDeCloche || e.Kind == EntityKind.BabaYaga;
        // Le Réveil ne sort que des monticules, la Tête de Cloche que des Sanctions : ils ne réapparaissent pas.
        if (e.Kind != EntityKind.Reveil && e.Kind != EntityKind.TeteDeCloche && e.Kind != EntityKind.BabaYaga) respawns.Add((e.Kind, zone, Time.time + CannonRespawnDelay, round));
        // Chez tous (hôte compris, tout de suite) : effet et disparition de l'entité.
        net.ToAll("EX|" + NetworkGame.F(pos.x) + "|" + NetworkGame.F(pos.y + 1f) + "|" + NetworkGame.F(pos.z) + "|" + id + "|" + (shatter ? 1 : 0));
        if (entities.TryGetValue(id, out var left) && left != null) Destroy(left.gameObject);
        entities.Remove(id);
        watching.Remove(id);
    }

    // Entité percutée : explosion et membres en éclats, ou simple mort (un nuage de poussière). V0.7.22 (8.11) : 'blast' : explosion
    // sans membres en éclats (entité Normale percutée par un Jeton Noir).
    void OnEntitySmashed(Vector3 at, int id, bool shatter, bool blast = false)
    {
        Entity e = null;
        if (id >= 0 && (entities.TryGetValue(id, out e) || lingering.TryGetValue(id, out e)) && e != null)
        {
            // V0.7.33 : une entité cachée (hors de la zone de ce joueur) disparaît sans éclats.
            if (shatter && e.gameObject.activeSelf) e.Shatter();
            Destroy(e.gameObject);
        }
        if (id >= 0)
        {
            entities.Remove(id);
            lingering.Remove(id);
            lingerHideAt.Remove(id);
            if (!net.IsHost) removedEntities.Add(id);
            watching.Remove(id);
        }
        if (shatter || blast || id < 0) Explode(at);
        else
        {
            GameAudio.Play3D("pop", at, 0.9f, 20f, 0.1f, 0.6f);
            Fx.Burst(at, Fx.Dirt, 16, 2.5f, 0.1f);
        }
    }

    // Même explosion que Le Réveil (Fx.Explosion), avec des éclats sombres.
    static void Explode(Vector3 at)
    {
        GameAudio.Play3D("cannon_impact", at, 1f, 35f, 0.05f, 0.7f);
        Vector3 ground = Physics.Raycast(at, Vector3.down, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point : at + Vector3.down;
        Fx.Explosion(at, ground, GameArt.Lit("Eclats", new Color(0.12f, 0.12f, 0.12f), null, 0.2f));
        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(cam.transform.position, at);
            if (d < 10f) OrbitCamera.Shake(Mathf.Lerp(0.7f, 0.1f, d / 10f));
        }
    }

    // Messages du Canon (renvoie false si le message n'en est pas un).
    bool HandleCannonMessage(string from, string[] f, bool host)
    {
        switch (f[0])
        {
            case "CE" when host && f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                Beacon b = beacons.Get(id);
                if (b != null && b.Kind == DeviceKind.Canon && !CannonOccupied(id))
                {
                    cannonOccupants[id] = from;
                    net.ToPeer(from, "CI|" + id);
                }
                else net.ToPeer(from, "CR|" + id);
                return true;
            }
            case "CX" when host && f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                if (cannonOccupants.TryGetValue(id, out string who) && who == from) cannonOccupants.Remove(id);
                return true;
            }
            case "CI" when f.Length >= 2:
                if (cannonState == CannonState.Entering && cannon != null && cannon.Id == NetworkGame.I(f[1])) EnterCannon();
                return true;
            case "CR" when f.Length >= 2:
                if (cannonState == CannonState.Entering)
                {
                    cannonState = CannonState.None;
                    cannon = null;
                    hud.Toast(Loc.T("Quelqu'un est déjà dans ce Canon."));
                }
                return true;
            case "CF" when f.Length >= 3:
            {
                Beacon b = beacons.Get(NetworkGame.I(f[1]));
                if (b != null) b.FireCanon(NetworkGame.P(f[2]));
                return true;
            }
            case "CA" when f.Length >= 4:
                if (from != net.MyId)
                    GameAudio.Play3D("cannon_arrive", new Vector3(NetworkGame.P(f[1]), NetworkGame.P(f[2]), NetworkGame.P(f[3])), 1f, CannonArriveRange, 0.05f);
                return true;
            case "CK" when host && f.Length >= 2:
                SmashEntity(NetworkGame.I(f[1]));
                return true;
            case "EX" when f.Length >= 4:
                OnEntitySmashed(new Vector3(NetworkGame.P(f[1]), NetworkGame.P(f[2]), NetworkGame.P(f[3])),
                    f.Length >= 6 ? NetworkGame.I(f[4]) : -1, f.Length >= 6 && f[5] == "1", f.Length >= 6 && f[5] == "2");
                return true;
            case "CP" when host && f.Length >= 4:
                net.ToPeer(f[1], "KB|" + f[2] + "|" + f[3]);
                return true;
            case "KB" when f.Length >= 3:
                if (!status.Dead && !Teleporting && !CannonFlying && !InCannon)
                    player.Knockback(new Vector3(NetworkGame.P(f[1]), 0f, NetworkGame.P(f[2])), CannonKnockback);
                return true;
        }
        return false;
    }

    // Partie quittée ou recommencée : plus de Canon en cours.
    void ResetCannon()
    {
        if (cannonState != CannonState.None && player != null)
        {
            player.SetFrozen(false);
            avatar.SetHidden(false);
        }
        cannonState = CannonState.None;
        cannon = null;
        OrbitCamera.CannonEye = null;
        OrbitCamera.FlightLook = null;
        if (hud != null) hud.SetCannonMode(false);
        if (localCannonBall != null) localCannonBall.SetActive(false);
        cannonOccupants.Clear();
        respawns.Clear();
    }
}
