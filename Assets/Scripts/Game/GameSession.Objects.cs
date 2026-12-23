using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Télévision, Trampoline, Cloche Décorative (GDD 7.6 à 7.8 ; V0.7.2 : plus d'objets uniques posés en Zone 1, ils sortent des
// Super Monticules et les Cloches pendent dans les zones 2+), Protocole, commande /give, Le Réveil (explosion)
// et lumières affolées par Le Roi. (V0.6.10 : plus de sujets de test, /info, /hello et /step1 ont quitté le Terminal.)
// Messages : BV|... (comme BW, sans animation : appareils déjà posés, envoyés à un joueur qui arrive).
public partial class GameSession
{
    // ================= Objets posés au début de la partie =================

    // Hôte : V0.6.13 (7.10) : le Protocole, posé au sol du Hub de départ, près du centre de la piste. (V0.7.2 : la Télévision
    // et le Trampoline ne sont plus posés dans la Zone 1, et il n'y a plus de Cloche Décorative au sol de la Zone 1.)
    void PlaceUniqueObjects()
    {
        if (!net.IsHost || zones.Count == 0) return;
        Vector3 hubCenter = WorldBuilder.HubCenter(1);
        PlaceDevice(DeviceKind.Protocole, hubCenter + new Vector3(0.9f, 0f, -1.1f), 200f, "");
        PlaceCassette();
        PlaceSubjectList();
        PlaceWrench();
        PlaceOfficeMonkey();
        PlaceNoticeLiv();
        PlaceLettreLiv();
        PlaceSymWrench();
        PlaceSymRabbit();
    }

    // V0.8.9 (19, Note 02) : une Peluche Lapin (O6) sur la commode de la photo d'Anastasia, au Bureau SYM ; objet comme les autres
    // (contour blanc, ramassée et reposée par les joueurs).
    void PlaceSymRabbit()
    {
        if (ControlWing.RabbitSpot == null)
        {
            Debug.LogWarning("Peluche Lapin : commode du Bureau SYM introuvable.");
            return;
        }
        PlaceDevice(DeviceKind.Lapin, ControlWing.RabbitSpot.position, ControlWing.RabbitSpot.eulerAngles.y, "");
    }

    // V0.8.8 (19, Note 13) : une Clef à Molette (S5) sur l'établi du Bureau SYM, à côté du robot ; objet comme les autres (contour
    // blanc, ramassée et reposée par les joueurs).
    void PlaceSymWrench()
    {
        if (ControlWing.WrenchSpot == null)
        {
            Debug.LogWarning("Clef à Molette : établi du Bureau SYM introuvable.");
            return;
        }
        PlaceDevice(DeviceKind.ClefMolette, ControlWing.WrenchSpot.position, ControlWing.WrenchSpot.eulerAngles.y, "");
    }

    // V0.8.6 (17.4, S7) : la Lettre LIV, à plat sur une commode du Bureau SYM.
    void PlaceLettreLiv()
    {
        if (ControlWing.LetterSpot == null)
        {
            Debug.LogWarning("Lettre LIV : commode du Bureau SYM introuvable.");
            return;
        }
        PlaceDevice(DeviceKind.LettreLiv, ControlWing.LetterSpot.position, ControlWing.LetterSpot.eulerAngles.y, "");
    }

    // V0.8.2 (17.3) : hôte : le Métronome en marche sur le podium du Hub 0, posé quand le Hub 0 est construit (avec la zone 5), une
    // fois par partie ; un objet Métronome comme les autres (on peut le ramasser).
    bool hubZeroMetronomePlaced;

    public void PlaceHubZeroMetronome(Vector3 pos, float yaw)
    {
        if (!net.IsHost || !net.InGame || hubZeroMetronomePlaced) return;
        hubZeroMetronomePlaced = true;
        PlaceDevice(DeviceKind.Metronome, pos, yaw, "");
    }

    // V0.8.2 (17.4, S6 ; Note 07) : la Notice LIV sur le bureau du Bureau L.I.V., lisible depuis la chaise.
    void PlaceNoticeLiv()
    {
        if (ControlWing.NoticeSpot == null)
        {
            Debug.LogWarning("Notice LIV : bureau du Bureau L.I.V. introuvable.");
            return;
        }
        PlaceDevice(DeviceKind.NoticeLiv, ControlWing.NoticeSpot.position, ControlWing.NoticeSpot.eulerAngles.y, "");
    }

    // Hôte : pose un appareil, annoncé à tous et gardé pour les joueurs qui arrivent ; 'placer' : joueur qui l'a posé
    // ("" : génération du terrain, sans animation ni tintement).
    // 'chain' : Cloche suspendue au plafond (longueur de sa chaîne).
    int PlaceDevice(DeviceKind kind, Vector3 pos, float yaw, string placer, bool hanging = false, float chain = 0f)
    {
        int id = nextBeaconId++;
        string msg = "BW|" + id + "|" + NetworkGame.F(pos.x) + "|" + NetworkGame.F(pos.y) + "|" + NetworkGame.F(pos.z) + "|" + (int)kind
            + "|" + NetworkGame.F(yaw) + "|" + placer + "|" + (chain > 0f ? NetworkGame.F(chain) : hanging ? "1" : "0");
        beaconMessages[id] = msg;
        net.ToAll(msg);
        return id;
    }

    // V0.6.14 (Pion, 8.4) : un Canard en Plastique (coloré ou non), une Cloche Décorative (V0.7.2) ou une Peluche posé par un
    // joueur à 5 m ou moins d'un Pion en état curieux : le plus proche vient le prendre et l'emporte.
    void OfferToPions(int deviceId, DeviceKind kind, Vector3 pos)
    {
        ItemType item = Beacon.ItemOf(kind);
        if (!Items.IsDuck(item) && !Items.IsPlush(item) && !Items.IsBell(item)) return;
        Pion best = null;
        float bestDist = float.MaxValue;
        foreach (var e in entities.Values)
        {
            if (!(e is Pion pion)) continue;
            float d = Vector3.Distance(pion.transform.position, pos);
            if (d < bestDist && d <= GameRules.PionWatchDistance + 0.5f) { bestDist = d; best = pion; }
        }
        best?.OfferPlaced(deviceId, pos);
    }

    // Le Pion arrive sur l'objet : il disparaît du sol (comme ramassé) et le Pion le porte.
    public ItemType TakeDevice(Entity entity, int deviceId)
    {
        Beacon device = beacons.Get(deviceId);
        if (device == null || CannonOccupied(deviceId) || !beaconMessages.Remove(deviceId)) return ItemType.None;
        net.ToAll("BZ|" + deviceId);
        return device.Item;
    }

    // Appareil posé (live : à l'instant, par un joueur ; sinon déjà là quand on arrive dans la partie).
    void OnDevicePlaced(Beacon b, string placer, bool live)
    {
        if (b == null) return;
        // V0.7.11 (Note 15) : la Boule de Disco s'allume (lumières, musique) dès qu'elle sort d'un Super Monticule, comme quand un
        // joueur la pose.
        if (b.IsDisco) b.ActivateDisco();
        if (live && placer.Length > 0)
        {
            b.PlayPlaced();
            if (Beacon.IsBellKind(b.Kind)) RingBell(b);
        }
    }

    // Mort du joueur : ses objets uniques retombent au sol près du corps, posés comme avant.
    void PlaceNear(ItemType type, Vector3 center)
    {
        Vector2 o = Random.insideUnitCircle * 0.9f;
        Vector3 probe = center + new Vector3(o.x, 0.5f, o.y);
        Vector3 pos = Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point : center + Vector3.down * 0.9f;
        net.ToHost("BN|" + NetworkGame.F(pos.x) + "|" + NetworkGame.F(pos.y) + "|" + NetworkGame.F(pos.z) + "|" + (int)Beacon.KindOf(type)
            + "|" + NetworkGame.F(Random.Range(0f, 360f)));
    }

    void UpdateObjects()
    {
        UpdateTrampolines();
    }

    // ---------- Télévision ----------

    // ---------- Trampoline ----------

    // Un peu moins que la hauteur du sol du Hub au sommet du Chapiteau ; un plafond l'arrête (collision normale).
    static float TrampolineSpeed => Mathf.Sqrt(2f * -GameRules.Gravity * GameRules.AirGravityMultiplier(false) * TrampolineReach);
    // Hauteur d'un rebond (joueurs, Super Balles).
    public static float TrampolineReach => WorldBuilder.ChapiteauTop * GameRules.TrampolineJumpFraction;
    // V0.7.5 (Note 04) : on rebondit dès qu'on retombe sur la toile (1,2 m de large), pas seulement en son centre : un Trampoline
    // déterré, au milieu des joueurs qui l'entourent, s'utilise tout de suite (avant : 0,6 m, le centre seulement).
    const float TrampolineRadius = 0.85f, BounceCooldown = 0.35f;
    float bounceAt = -10f;
    readonly Dictionary<string, float> remoteBounceAt = new Dictionary<string, float>();
    readonly HashSet<string> remoteOnTrampoline = new HashSet<string>();

    void UpdateTrampolines()
    {
        Beacon pad = TrampolineUnder(player.transform.position);
        if (pad != null && !status.Dead && !Teleporting && !InCannon && !CannonFlying && localDig < 0
            && Time.time - bounceAt > BounceCooldown && player.VerticalSpeed <= 0.5f)
        {
            bounceAt = Time.time;
            player.Launch(TrampolineSpeed);
            Bounce(pad);
            net.ToHost("NZ");
        }
        // Les autres personnages qui rebondissent : même son, même animation (sans message réseau).
        foreach (var rp in net.Remotes.Values)
        {
            if (rp == null) continue;
            Beacon under = rp.Dead ? null : TrampolineUnder(rp.transform.position);
            bool on = under != null;
            bool was = remoteOnTrampoline.Contains(rp.PlayerId);
            if (on && !was && (!remoteBounceAt.TryGetValue(rp.PlayerId, out float t) || Time.time - t > BounceCooldown))
            {
                remoteBounceAt[rp.PlayerId] = Time.time;
                Bounce(under);
                rp.PlayBounce();
            }
            if (on) remoteOnTrampoline.Add(rp.PlayerId);
            else remoteOnTrampoline.Remove(rp.PlayerId);
        }
    }

    public static void TrampolineBounce(Beacon pad) => Bounce(pad);

    // Trampoline sous des pieds (ou sous une Super Balle) à cet endroit.
    public Beacon TrampolineAtFeet(Vector3 feet) => TrampolineUnder(feet + Vector3.up * 0.9f);

    static void Bounce(Beacon pad)
    {
        pad.PlayPlaced();
        GameAudio.Play3D("spring", pad.transform.position + Vector3.up * GameRules.TrampolineHeight, 1f, 25f, 0.1f);
    }

    Beacon TrampolineUnder(Vector3 center)
    {
        Vector3 feet = center + Vector3.down * 0.9f;
        foreach (var b in beacons.Placed)
        {
            if (b == null || b.Kind != DeviceKind.Trampoline) continue;
            Vector3 d = feet - b.transform.position;
            if (new Vector2(d.x, d.z).magnitude < TrampolineRadius && d.y > -0.25f && d.y < GameRules.TrampolineHeight + 0.3f) return b;
        }
        return null;
    }

    // ---------- Cloche Décorative ----------

    // Posée, elle tinte : chaque joueur qui la voit (aucun mur entre eux) l'entend et en est obnubilé, la caméra forcée de la
    // fixer, jusqu'à ce qu'un mur les sépare (et il perd 20 de sérénité). V0.7.2 : si un Pion l'emporte, elle obnubile
    // encore : la caméra suit la Cloche dans ses bras.
    int bellObsession = -1;
    // V0.7.11 (Note 01) : libéré d'une cloche par deux aboiements d'un autre joueur, jusqu'à cette heure.
    float bellImmuneUntil = -10f;
    Vector3 bellLastPoint;
    float bellGoneAt = -1f;

    void RingBell(Beacon bell)
    {
        if (!net.InGame || status.Dead || Time.time < bellImmuneUntil || !BellInSight(bell)) return;
        GameAudio.Play3D("bell_deco", BellPoint(bell), 1f, GameRules.BellSightRange, 0f);
        bellObsession = bell.Id;
        OrbitCamera.BellStrike();
        // Note 07 du chapitre 14 (V0.6) : obnubilé par un son de cloche, -20 de sérénité.
        LoseBellSerenity();
    }

    static Vector3 BellPoint(Beacon bell) => bell.transform.position + Vector3.up * GameRules.BellHeight * 0.55f;

    bool BellInSight(Beacon bell) => BellInSight(BellPoint(bell));

    bool BellInSight(Vector3 point)
    {
        Vector3 head = player.transform.position + Vector3.up * 0.6f;
        if (Vector3.Distance(head, point) >= GameRules.BellSightRange) return false;
        // Ni le Pion qui la porte ni les autres entités ne cachent la Cloche : seuls les murs et le décor.
        foreach (var hit in Physics.RaycastAll(head, point - head, Vector3.Distance(head, point), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<Entity>() == null && hit.collider.GetComponentInParent<PlayerController>() == null
                && hit.collider.GetComponentInParent<RemotePlayer>() == null) return false;
        return true;
    }

    Vector3? BellLook()
    {
        if (bellObsession < 0) return null;
        Beacon bell = beacons.Get(bellObsession);
        Vector3 point;
        if (bell != null)
        {
            point = bellLastPoint = BellPoint(bell);
            bellGoneAt = -1f;
        }
        else
        {
            // Emportée par un Pion : on suit le Pion le plus proche de l'endroit où elle était, qui porte une Cloche.
            Pion carrier = null;
            float best = 6f;
            foreach (var e in entities.Values)
                if (e is Pion pion && Items.IsBell(pion.Carried))
                {
                    float d = Vector3.Distance(pion.CarriedPoint, bellLastPoint);
                    if (d < best) { best = d; carrier = pion; }
                }
            if (carrier != null)
            {
                point = bellLastPoint = carrier.CarriedPoint;
                bellGoneAt = -1f;
            }
            else
            {
                // L'état du Pion (objet porté) arrive un peu après la disparition de la Cloche du sol.
                if (bellGoneAt < 0f) bellGoneAt = Time.time;
                if (Time.time - bellGoneAt > 1f) { bellObsession = -1; bellGoneAt = -1f; return null; }
                point = bellLastPoint;
            }
        }
        if (status.Dead || Teleporting || !BellInSight(point))
        {
            bellObsession = -1;
            return null;
        }
        return point;
    }

    // ================= /give (hôte) =================

    // "/give 1" : une Balise (ID du Terminal) ; "/give O12" : un Trampoline (autres objets) ; "/give 5" : parfumé.
    public string Give(string arg)
    {
        if (!net.IsHost) return null;
        ItemDef def = Items.ByAnyId(arg);
        if (def == null) return Loc.F("Aucun objet n'a l'ID {0}.", arg.ToUpperInvariant());
        if (def.type == ItemType.TeleporteurInverse)
        {
            net.ToAll("VN|" + CurrentHub());
            return Loc.T("Le Téléporteur Inversé est apparu au centre du Hub.");
        }
        if (def.type == ItemType.ParfumOdorant)
        {
            StartPerfume();
            return Loc.T("Vous êtes parfumé.");
        }

        // V0.7.31 : la Sacoche donne la 6e case.
        if (def.type == ItemType.Sacoche)
        {
            GainSatchel();
            return Loc.F("Vous avez reçu : {0}.", def.name);
        }
        if (!HasFreeSlot) return Loc.F("Votre inventaire est plein ! Impossible de recevoir {0}.", def.name);
        status.Add(def.type);
        return Loc.F("Vous avez reçu : {0}.", def.name);
    }

    // ================= Le Réveil =================

    // Hôte : il sort du monticule creusé.
    void SpawnReveil(Vector3 pos)
    {
        int zone = WorldBuilder.ZoneAt(pos);
        if (zone < 1 || zone > zones.Count || phase != Phase.Running) return;
        var e = Entity.Create<Reveil>(entitiesRoot, nextEntityId++, pos, Random.Range(0f, 360f), zones[zone - 1].nav);
        e.Zone = zone;
        entities[e.Id] = e;
    }

    // Explosion (hôte) : les joueurs dans le rayon (Hub compris) sont blessés et repoussés ; hors du Hub, les objets posés
    // ou à ramasser sont détruits (V0.7.30 : les Canons aussi, même occupés).
    public void Explode(Entity entity, Vector3 center, float radius, int damage, float knockback, bool destroyObjects = true)
    {
        foreach (var p in PlayerPresence.All)
            if (p != null && p.Alive && Vector3.Distance(p.Position, center) <= radius + 0.4f) Hit(entity, p.PlayerId, damage, knockback);
        if (!destroyObjects || WorldBuilder.IsInHub(center)) return;
        foreach (var b in new List<Beacon>(beacons.Placed))
        {
            if (b == null || b.IsHub || WorldBuilder.IsInHub(b.transform.position)) continue;
            if (Vector3.Distance(b.transform.position, center) > radius + 0.5f || !beaconMessages.Remove(b.Id)) continue;
            net.ToAll("BZ|" + b.Id);
        }
        foreach (var kv in new List<KeyValuePair<int, ItemPickup>>(items))
        {
            if (kv.Value == null || picked.Contains(kv.Key) || WorldBuilder.IsInHub(kv.Value.transform.position)) continue;
            if (Vector3.Distance(kv.Value.transform.position, center) > radius + 0.5f) continue;
            picked.Add(kv.Key);
            net.ToAll("IR|" + round + "|" + kv.Key);
        }
    }

    // /spawn 9 : près de l'hôte s'il est dans le labyrinthe (sinon au hasard dans la zone de son Hub).
    string SpawnReveilNearHost(System.Random rnd)
    {
        Vector3 me = player.transform.position;
        int zone = Mathf.Clamp(WorldBuilder.ZoneAt(me), 1, zones.Count);
        MazeNav nav = zones[zone - 1].nav;
        if (!nav.Ready) nav.BuildAll();
        int node = WorldBuilder.IsInHub(me) ? -1 : nav.RandomNode(0, rnd, me, 5f, 10f);
        if (node < 0) node = nav.RandomNode(0, rnd, me, 30f);
        if (node < 0) return Loc.T("Impossible pour le moment.");
        var e = Entity.Create<Reveil>(entitiesRoot, nextEntityId++, nav.Position(node), (float)rnd.NextDouble() * 360f, nav);
        e.Zone = zone;
        entities[e.Id] = e;
        return Loc.F("Un Réveil sonne quelque part dans la Zone {0}...", zone.ToString());
    }

    // ================= Le Roi : lumières affolées, flash =================

    // Les néons à moins de 30 m d'un Roi clignotent frénétiquement (chez chaque joueur) ; repéré par un Roi, le joueur reçoit
    // un flash lumineux sur son écran.
    readonly HashSet<int> roiHunting = new HashSet<int>();

    void UpdateRoiEffects()
    {
        FlickerLight.Frenzy.Clear();
        // Exécuté par un Roi, un Cavalier ou une Tête de Cloche : les néons alentour s'affolent chez la victime, jusqu'à sa mort.
        FlickerLight.Surge = KillCam.Flashing;
        if (FlickerLight.Surge) FlickerLight.Frenzy.Add(player.transform.position);
        foreach (var e in entities.Values)
        {
            if (!(e is Roi roi)) continue;
            // (Une fois mort, tout s'apaise autour du corps, même si le Roi est encore là.)
            if (OrbitCamera.DeathView < 0f) FlickerLight.Frenzy.Add(roi.transform.position);
            bool hunting = roi.Current >= Roi.State.Aim && roi.Current <= Roi.State.Recover && roi.TargetId == net.MyId && !status.Dead;
            if (hunting && roiHunting.Add(roi.Id)) hud.FlashWhite();
            else if (!hunting) roiHunting.Remove(roi.Id);
        }
    }

    // Joueur qui arrive : ballons déjà poussés.
    void SendObjectSnapshot(string to)
    {
        foreach (var ball in HubBall.All.Values)
            if (ball != null && ball.Moved) net.ToPeer(to, "BL|" + net.MyId + "|" + ball.State);
    }

    // Le joueur local vient de pousser un ballon : l'hôte le relaie aux autres.
    // V0.7.27 : BH (avant : BK, partagé avec l'aboiement et distingué seulement par le nombre de champs).
    public void SendBallKick(HubBall ball) => net.ToHost("BH|" + ball.State);
}
