using System.Collections.Generic;

// V0.7.26 (17.3) : costumes vides du Vestiaire. Au Bouton Rouge, chez chaque joueur, ceux des skins choisis par les joueurs de la
// partie disparaissent et une piste de sang mène de l'Ascenseur jusque sous l'un d'eux (tiré avec la graine de la partie : le même
// chez tous, sans message réseau). Une nouvelle partie les remet en place.
public partial class GameSession
{
    // V0.7.35 : délégué créé une seule fois (appelé à chaque image : une lambda neuve à chaque appel nourrissait le ramasse-miettes).
    System.Func<ICollection<int>> rosterSkins;

    void UpdateVestiaireCostumes()
    {
        if (rosterSkins == null) rosterSkins = RosterSkins;
        ControlWing.SyncCostumes(seed, phase == Phase.Running, rosterSkins);
    }

    ICollection<int> RosterSkins()
    {
        var skins = new HashSet<int>();
        foreach (var p in net.Roster.Values) skins.Add(p.character);
        return skins;
    }
}
