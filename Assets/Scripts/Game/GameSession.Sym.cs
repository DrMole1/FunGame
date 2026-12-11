using System.Collections;
using UnityEngine;

// V0.8.2 (17.3) : boulons de la boîte de Rasput du Hub 0, chute vers le Bureau SYM, barre de fer et ascenseurs.
// L'hôte tient l'état (bits 17 et 18 : boulons retirés ; bit 19 : ascenseurs activés), transmis avec l'état de la partie (G, 22e champ)
// pour qui arrive en cours de route. Messages (rares, aucun coût réseau notable) :
// XB|boulon (joueur -> hôte : retire un boulon, Clef à Molette en main) -> XR|boulons|boulon (tous : le boulon saute, le ressort se
// contracte, puis la tête est propulsée) ; XI (joueur -> hôte : retire la barre de fer) -> XJ (tous : la barre tombe, la fumée s'en va,
// les ascenseurs sont activés) ; XS|ascenseur (joueur -> hôte : clic sur un boîtier d'ascenseur désactivé) -> XS|ascenseur|joueur
// (tous les autres entendent Ascenseur_OFF). La chute et la téléportation d'un ascenseur à l'autre restent locales : le joueur est
// ensuite vu là où il arrive, comme après tout déplacement.
public partial class GameSession
{
    const int BoltShift = 17, BoltMask = 3 << BoltShift, LiftActiveBit = 1 << 19;

    // Boulons retirés (un bit chacun : 0, le premier, à gauche ; 1, le second, à droite, un peu plus bas).
    public static int BoltBits { get; private set; }
    public static int BoltsRemoved => (BoltBits & 1) + ((BoltBits >> 1) & 1);
    public static bool SymLiftActive { get; private set; }

    int SymFlags => (BoltBits << BoltShift) | (SymLiftActive ? LiftActiveBit : 0);

    // Écran des manches du Hub 0 : nombre de joueurs au premier Bouton Rouge (reçu avec l'état de la partie).
    int experienceSubjects;

    // Chute dans la boîte de Rasput ou téléportation d'un ascenseur à l'autre en cours (fondu au noir).
    bool symTransit;

    // Le joueur local retire un boulon de la boîte de Rasput (la Clef à Molette sélectionnée).
    public void RemoveBolt(int bolt)
    {
        if (status.Dead || bolt < 0 || bolt > 1 || (BoltBits & (1 << bolt)) != 0 || SelectedItem != ItemType.ClefMolette) return;
        Gesture(PlayerGesture.Use);
        net.ToHost("XB|" + bolt);
    }

    // Le joueur local retire la barre de fer du boîtier de l'ascenseur du Bureau SYM.
    public void PullIronBar()
    {
        if (status.Dead || SymLiftActive) return;
        Gesture(PlayerGesture.Use);
        net.ToHost("XI");
    }

    // Le joueur local clique sur le boîtier de la cabine d'un ascenseur.
    public void UseLiftBox(int id)
    {
        LiftBox box = LiftBox.Get(id);
        if (status.Dead || symTransit || box == null) return;
        Gesture(PlayerGesture.Use);
        if (!SymLiftActive)
        {
            // Désactivé : rien qu'un son, entendu par tous (les autres l'entendent par l'hôte).
            GameAudio.Play3D("ascenseur_off", box.SoundPoint, 1f, 20f, 0.03f);
            net.ToHost("XS|" + id);
            return;
        }
        LiftBox other = LiftBox.Get(id == LiftBox.Vestiaire ? LiftBox.Sym : LiftBox.Vestiaire);
        if (other == null) return;
        StartCoroutine(LiftTransit(other));
    }

    // Ascenseur activé : Ascenseur_ON (ce joueur seulement), fondu au noir, arrivée dans l'autre cabine, retour en douceur.
    IEnumerator LiftTransit(LiftBox to)
    {
        symTransit = true;
        GameAudio.Play2D("ascenseur_on", 1f);
        ScreenFade.To(1f, 0.7f);
        yield return new WaitForSeconds(0.85f);
        if (!status.Dead && player != null) player.Teleport(to.ArrivalPosition, to.ArrivalYaw);
        OrbitCamera.Face(to.ArrivalYaw);
        yield return new WaitForSeconds(0.25f);
        ScreenFade.To(0f, 1.1f);
        yield return new WaitForSeconds(0.6f);
        symTransit = false;
    }

    // Le joueur local entre dans la boîte vide de Rasput (Hub 0) : il tombe dans un trou noir, où l'on ne voit rien, et arrive 1 s
    // plus tard dans le Bureau SYM. 'hold' : le milieu de la boîte (sa chute y est recentrée).
    public void FallIntoRasputBox(Vector3 hold)
    {
        if (status.Dead || symTransit || player == null) return;
        StartCoroutine(FallToSym(hold));
    }

    // Une chute dans la boîte de Rasput ou un passage d'ascenseur en cours : le retour au Hub du joueur "tombé hors du monde" attend.
    public bool InSymTransit => symTransit;

    // V0.8.5 : la chute ne se pilote plus. Dès qu'il passe sous le sol du Hub, le joueur est immobilisé et recentré dans le puits ; il
    // tombe 1 s dans le noir (fondu au noir à la fin). V0.8.6 : il entre alors dans le toboggan du Bureau SYM, qui débouche par le
    // mur ouest (avant : il retombait par un trou du plafond). S'il n'est pas arrivé dans le Bureau (ce qui ne doit pas arriver), il y
    // est replacé : passer dans la boîte, c'est toujours arriver au Bureau SYM.
    IEnumerator FallToSym(Vector3 hold)
    {
        symTransit = true;
        player.Immobilize(GameRules.SymFallTime + 8f);
        Vector3 p = player.transform.position;
        player.Teleport(new Vector3(hold.x, p.y, hold.z), player.transform.eulerAngles.y);
        yield return new WaitForSeconds(Mathf.Max(0f, GameRules.SymFallTime - GameRules.SymFallFade));
        ScreenFade.To(1f, GameRules.SymFallFade);
        yield return new WaitForSeconds(GameRules.SymFallFade);
        float yaw = ControlWing.SymLandingYaw;
        Toboggan tube = ControlWing.SymSlide;
        if (player != null && !status.Dead)
        {
            if (tube != null && !Sliding)
            {
                player.Teleport(tube.Entry, yaw);
                EnterToboggan(tube);
            }
            else player.Teleport(ControlWing.SymLanding, yaw);
        }
        ScreenFade.To(0f, 0.6f);
        // Descente du toboggan (quelques secondes au plus).
        float wait = 0f;
        while (Sliding && slide == tube && player != null && !status.Dead && wait < 6f)
        {
            wait += Time.deltaTime;
            yield return null;
        }
        if (Sliding && slide == tube) LeaveToboggan(true);
        if (player != null && !status.Dead)
        {
            Vector3 at = ControlWing.InSymOffice(player.transform.position) ? player.transform.position : ControlWing.SymLanding;
            player.Teleport(at, yaw);
            OrbitCamera.Face(yaw);
        }
        if (player != null) player.ReleaseImmobilize();
        symTransit = false;
    }

    bool HandleSymMessage(string from, string[] f, bool host)
    {
        switch (f[0])
        {
            case "XB" when host:
            {
                int bolt = f.Length >= 2 ? NetworkGame.I(f[1]) : -1;
                if (bolt < 0 || bolt > 1 || (BoltBits & (1 << bolt)) != 0) return true;
                net.ToAll("XR|" + (BoltBits | (1 << bolt)) + "|" + bolt);
                return true;
            }
            case "XR":
            {
                int bits = f.Length >= 3 ? NetworkGame.I(f[1]) & 3 : BoltBits;
                int bolt = f.Length >= 3 ? NetworkGame.I(f[2]) : -1;
                if (bits == BoltBits) return true;
                BoltBits = bits;
                HubZero.Current?.ApplyBolts(bits, bolt);
                if (host) BroadcastState();
                return true;
            }
            case "XI" when host:
                if (!SymLiftActive) net.ToAll("XJ");
                return true;
            case "XJ":
                if (SymLiftActive) return true;
                SymLiftActive = true;
                IronBar.Current?.SetPulled(true, true);
                if (host) BroadcastState();
                return true;
            case "XS" when host && f.Length == 2:
                net.ToAll("XS|" + f[1] + "|" + from);
                return true;
            case "XS" when f.Length >= 3:
            {
                if (f[2] == net.MyId) return true;
                LiftBox box = LiftBox.Get(NetworkGame.I(f[1]));
                if (box != null) GameAudio.Play3D("ascenseur_off", box.SoundPoint, 1f, 20f, 0.03f);
                return true;
            }
        }
        return false;
    }

    // État reçu (joueur qui arrive, nouvelle partie) : tout est mis en place sans animation.
    void ApplySymFlags(int flags)
    {
        int bits = (flags & BoltMask) >> BoltShift;
        bool lift = (flags & LiftActiveBit) != 0;
        if (bits != BoltBits)
        {
            BoltBits = bits;
            HubZero.Current?.ApplyBolts(bits, -1);
        }
        if (lift != SymLiftActive)
        {
            SymLiftActive = lift;
            IronBar.Current?.SetPulled(lift, false);
        }
    }

    // Nouvelle partie, retour au lobby : plus de fondu en cours.
    void ResetSymTransit()
    {
        symTransit = false;
        ScreenFade.Clear();
    }
}
