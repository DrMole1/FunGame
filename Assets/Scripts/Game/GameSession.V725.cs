using System.Collections.Generic;
using UnityEngine;

// V0.7.25 : nouveautés partagées entre les joueurs. Tous ces messages sont rares (un par événement) : aucun coût réseau notable.
// - Horloges du Blockhaus : un joueur resté 7 s près d'une horloge demande le tirage (WC|horloge, joueur -> hôte) ; une fois sur deux,
//   l'hôte la fige pour tous (WF|horloge).
// - Téléphone piégé (EE5) : clic (WP|téléphone, joueur -> hôte) -> explosion chez tous (WQ|téléphone|joueur|seul). Le joueur qui a
//   décroché, s'il est seul dans la partie, subit 20 dégâts, perd 20 points de sérénité et est violemment repoussé ; sinon il meurt
//   ("Le joueur X est décédé de mort naturelle provoquée").
// - Tour rouge : le joueur qui franchit la ligne du dernier étage prévient l'hôte (WT|piège), qui fait apparaître une Tour temporaire,
//   inactive ; dès qu'un joueur la regarde (WA|entité, joueur -> hôte), elle s'éveille ; elle disparaît au bout de 2 minutes.
public partial class GameSession
{
    readonly HashSet<int> frozenClocks = new HashSet<int>(), explodedPhones = new HashSet<int>(), redTowersTriggered = new HashSet<int>();
    readonly HashSet<int> wakeRequested = new HashSet<int>();
    public const string TrappedPhoneCause = "TelephonePiege";

    void ClearV725()
    {
        frozenClocks.Clear();
        explodedPhones.Clear();
        redTowersTriggered.Clear();
        wakeRequested.Clear();
        clockSwing = 0f;
    }

    void SendV725Snapshot(string to)
    {
        foreach (int id in frozenClocks) net.ToPeer(to, "WF|" + id);
        foreach (int id in explodedPhones) net.ToPeer(to, "WQ|" + id + "||0");
    }

    // ---------- Horloges ----------

    public void AskClockFreeze(BlockClock clock)
    {
        if (clock == null || clock.Frozen || !net.InGame) return;
        net.ToHost("WC|" + clock.Id);
    }

    static void FreezeClock(int id)
    {
        foreach (var c in BlockClock.All) if (c != null && c.Id == id) c.Freeze();
    }

    // Balancement de la caméra devant une horloge (gardé un instant après, pour un retour en douceur).
    float clockSwing;

    // ---------- Téléphone piégé (EE5) ----------

    public void AnswerTrappedPhone(TrappedPhone phone)
    {
        if (phone == null || status.Dead || !net.InGame) return;
        Gesture(PlayerGesture.Use);
        net.ToHost("WP|" + phone.Id);
    }

    void PhoneExploded(int id, string victim, bool alone)
    {
        explodedPhones.Add(id);
        Vector3 at = Vector3.zero;
        bool known = TrappedPhone.All.TryGetValue(id, out var phone) && phone != null;
        if (known)
        {
            at = phone.transform.position;
            phone.Explode();
        }
        if (victim != net.MyId || status.Dead) return;
        if (alone)
        {
            DamageLocal(GameRules.TrappedPhoneDamage, TrappedPhoneCause, null, true);
            status.SetSerenity(status.Serenity - GameRules.TrappedPhoneSerenity);
            if (known && !status.Dead)
            {
                Vector3 away = player.transform.position - at;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -player.transform.forward;
                player.Knockback(away.normalized, GameRules.TrappedPhoneKnockback);
            }
        }
        else KillLocal(TrappedPhoneCause);
    }

    // ---------- Tour rouge : Tour temporaire ----------

    // Faux si le passage ne compte pas (la Tour temporaire n'apparaît que pendant une manche lancée par le Bouton Rouge).
    public bool TriggerRedTower(RedTowerTrap trap)
    {
        if (trap == null || status.Dead || !net.InGame || phase != Phase.Running) return false;
        net.ToHost("WT|" + trap.Id);
        return true;
    }

    void SpawnTemporaryTour(int trapId)
    {
        if (!RedTowerTrap.All.TryGetValue(trapId, out var trap) || trap == null) return;
        int zone = Mathf.Clamp(trapId / 100, 1, Mathf.Max(1, zones.Count));
        if (zone > zones.Count) return;
        MazeNav nav = zones[zone - 1].nav;
        if (nav != null && !nav.Ready) nav.BuildAll();
        var tour = Entity.Create<Tour>(entitiesRoot, nextEntityId++, trap.SpawnPoint, trap.SpawnYaw, nav);
        tour.Zone = zone;
        tour.MakeTemporary(GameRules.TemporaryTourLifetime);
        entities[tour.Id] = tour;
    }

    // Chaque joueur : une Tour temporaire encore inactive, vue en vision directe, s'éveille (l'hôte la réveille pour tous).
    void UpdateDormantTours()
    {
        if (status.Dead || !net.InGame) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        foreach (var e in entities.Values)
        {
            if (!(e is Tour t) || !t.Dormant || wakeRequested.Contains(t.Id)) continue;
            Vector3 chest = t.transform.position + Vector3.up * t.ChestHeight;
            Vector3 d = chest - cam.transform.position;
            if (d.sqrMagnitude > GameRules.TourSightRange * GameRules.TourSightRange) continue;
            Vector3 v = cam.WorldToViewportPoint(chest);
            if (v.z <= 0f || v.x < 0.1f || v.x > 0.9f || v.y < 0.05f || v.y > 0.95f) continue;
            if (Physics.Linecast(cam.transform.position, chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Entity>() != t && hit.collider.GetComponentInParent<PlayerController>() == null) continue;
            wakeRequested.Add(t.Id);
            net.ToHost("WA|" + t.Id);
        }
    }

    // ---------- Messages ----------

    bool HandleV725Message(string from, string[] f, bool host)
    {
        int id = f.Length >= 2 ? NetworkGame.I(f[1]) : int.MinValue;
        switch (f[0])
        {
            case "WC" when host && f.Length >= 2:
                if (!frozenClocks.Contains(id) && Random.value < GameRules.ClockFreezeChance) net.ToAll("WF|" + id);
                return true;
            case "WF" when f.Length >= 2:
                frozenClocks.Add(id);
                FreezeClock(id);
                return true;
            case "WP" when host && f.Length >= 2:
                if (!explodedPhones.Contains(id)) net.ToAll("WQ|" + id + "|" + from + "|" + (net.Roster.Count <= 1 ? 1 : 0));
                return true;
            case "WQ" when f.Length >= 4:
                PhoneExploded(id, f[2], f[3] == "1");
                return true;
            case "WT" when host && f.Length >= 2:
                if (phase == Phase.Running && redTowersTriggered.Add(id)) SpawnTemporaryTour(id);
                return true;
            case "WA" when host && f.Length >= 2:
                if (entities.TryGetValue(id, out var e) && e is Tour tour) tour.Wake();
                return true;
        }
        return false;
    }
}
