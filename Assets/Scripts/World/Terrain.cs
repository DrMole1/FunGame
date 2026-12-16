using UnityEngine;

// Environnements de terrain (chapitre 11). V0.7.14 : chaque zone est générée selon l'environnement Échiquier ; certaines zones
// contiennent en plus une structure, Château ou Blockhaus, posée sur les parcelles d'un des 12 gabarits du GDD (la zone est
// découpée en 4 x 4 parcelles ; la Neutral Room est au nord, l'entrée au sud).
//   - Zone 1 : aucune structure ;
//   - Zone 2 : toujours une structure (Château 50 %, Blockhaus 50 %) ;
//   - à partir de la Zone 3 : 70 % de chance (V0.7.17) d'avoir une structure (Château 50 %, Blockhaus 50 %) ;
//   - V0.7.27 (V0.7.30 : 6) : les premières zones ont toujours au moins un Château et au moins un Blockhaus ;
//   - V0.7.30 : une zone qui suit une zone sans structure en a forcément une (Château 50 %, Blockhaus 50 %).
// Le tirage ne dépend que de la graine et du numéro de la zone : tous les joueurs ont le même.
public enum TerrainKind : byte { Echiquier = 0, Chateau = 1, Blockhaus = 2 }

public static class Terrains
{
    // Parcelles bleues de chaque gabarit : (colonne d'ouest en est, rangée du nord (Neutral Room) au sud (entrée)), de 0 à 3.
    static readonly (int col, int row)[][] Templates =
    {
        new[] { (3, 0), (0, 1), (1, 1), (2, 1), (3, 1) },                   // 1
        new[] { (0, 0), (0, 1), (1, 1), (2, 1), (3, 1) },                   // 2
        new[] { (0, 0), (3, 0), (0, 1), (1, 1), (2, 1), (3, 1) },           // 3
        new[] { (1, 0), (2, 0), (1, 1), (2, 1) },                           // 4
        new[] { (0, 0), (1, 0), (2, 0), (3, 0), (0, 1) },                   // 5
        new[] { (0, 0), (1, 0), (2, 0), (3, 0), (3, 1) },                   // 6
        new[] { (0, 0), (1, 0), (2, 0), (3, 0), (0, 1), (3, 1) },           // 7
        new[] { (0, 0), (1, 0), (2, 0), (3, 0), (1, 1), (2, 1) },           // 8
        new[] { (0, 1), (1, 1), (2, 1), (3, 1), (3, 2) },                   // 9
        new[] { (0, 1), (1, 1), (2, 1), (3, 1), (0, 2) },                   // 10
        new[] { (0, 1), (1, 1), (2, 1), (3, 1), (3, 0), (3, 2) },           // 11
        new[] { (0, 1), (1, 1), (2, 1), (3, 1), (0, 0), (0, 2) },           // 12
    };

    public static int TemplateCount => Templates.Length;

    // Structure de la zone (Echiquier : aucune).
    public static TerrainKind StructureOf(int seed, int zone)
    {
        TerrainKind kind = RawStructureOf(seed, zone);
        if (zone < 2 || zone > GameRules.BothStructuresZones) return kind;
        // V0.7.27 (chapitre 11) : dans les 6 premières zones (V0.7.30 ; avant : 8), au moins un Château et au moins un Blockhaus. S'il en manque un,
        // une zone tirée d'après la graine le reçoit : une des zones de l'autre structure s'il y en a au moins deux (la proportion
        // de zones avec structure ne change pas), sinon une zone sans structure.
        int chateaux = 0, blockhaus = 0;
        for (int z = 2; z <= GameRules.BothStructuresZones; z++)
        {
            TerrainKind k = RawStructureOf(seed, z);
            if (k == TerrainKind.Chateau) chateaux++;
            else if (k == TerrainKind.Blockhaus) blockhaus++;
        }
        if (chateaux > 0 && blockhaus > 0) return kind;
        TerrainKind missing = chateaux == 0 ? TerrainKind.Chateau : TerrainKind.Blockhaus;
        TerrainKind other = missing == TerrainKind.Chateau ? TerrainKind.Blockhaus : TerrainKind.Chateau;
        TerrainKind from = Mathf.Max(chateaux, blockhaus) >= 2 ? other : TerrainKind.Echiquier;
        int count = 0;
        for (int z = 2; z <= GameRules.BothStructuresZones; z++) if (RawStructureOf(seed, z) == from) count++;
        int pick = Mathf.Min(count - 1, (int)(Hash01(seed, 0, 7) * count));
        for (int z = 2; z <= GameRules.BothStructuresZones; z++)
            if (RawStructureOf(seed, z) == from && pick-- == 0) return z == zone ? missing : kind;
        return kind;
    }

    // V0.7.30 : jamais deux zones sans structure de suite (à partir de la Zone 2 ; la Zone 1 n'en a jamais, la Zone 2 toujours).
    static TerrainKind RawStructureOf(int seed, int zone)
    {
        if (zone < 2) return TerrainKind.Echiquier;
        bool previousEmpty = true;
        for (int z = 2; z < zone; z++) previousEmpty = !Structured(seed, z, previousEmpty);
        return Structured(seed, zone, previousEmpty) ? StructureKind(seed, zone) : TerrainKind.Echiquier;
    }

    // Structure tirée pour la zone (70 % à partir de la Zone 3), forcée si la zone précédente n'en a pas.
    static bool Structured(int seed, int zone, bool previousEmpty) =>
        zone < 3 || previousEmpty || Hash01(seed, zone, 1) < GameRules.StructureChance;

    static TerrainKind StructureKind(int seed, int zone) =>
        Hash01(seed, zone, 2) < GameRules.ChateauChance ? TerrainKind.Chateau : TerrainKind.Blockhaus;

    // Gabarit (0 à 11) de la structure de la zone.
    public static int TemplateOf(int seed, int zone) => Mathf.Min(Templates.Length - 1, (int)(Hash01(seed, zone, 3) * Templates.Length));

    // Tirage dans [0, 1[ d'après la graine, la zone et un sel (hachage : deux zones voisines n'ont pas des tirages voisins, ce que
    // System.Random ne garantit pas avec des graines proches).
    static double Hash01(int seed, int zone, int salt)
    {
        ulong x = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)zone * 0xC2B2AE3D27D4EB4FUL ^ (ulong)(uint)salt * 0x165667B19E3779F9UL;
        x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27; x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return (x >> 11) * (1.0 / (1UL << 53));
    }

    public static bool InTemplate(int template, int col, int row)
    {
        foreach (var (c, r) in Templates[template]) if (c == col && r == row) return true;
        return false;
    }

    // Parcelle d'une cellule de la grille de la zone (34 x 34 cellules : parcelles de 9, 8, 9 et 8 cellules).
    public static int ParcelCol(int i) => Mathf.Clamp(i * 4 / WorldBuilder.ZoneCells, 0, 3);
    public static int ParcelRow(int j) => 3 - Mathf.Clamp(j * 4 / WorldBuilder.ZoneCells, 0, 3);

    // Première zone (à partir de 'from', en s'éloignant de part et d'autre) qui contient une structure de ce type ; 0 si aucune
    // dans les 'range' zones autour.
    public static int NearestZoneWith(int seed, TerrainKind kind, int from, int range = 200)
    {
        for (int d = 0; d <= range; d++)
            foreach (int z in new[] { from + d, from - d })
                if (z >= 1 && StructureOf(seed, z) == kind) return z;
        return 0;
    }

    // V0.8.8 (17.3, 19 Note 03) : zone du cadavre de Tête-de-Cloche : la première zone qui contient un Blockhaus (il y en a
    // toujours un dans les BothStructuresZones premières zones). Ex. : Blockhaus en zones 2 et 4 : zone 2.
    public static int SecretCorpseZone(int seed)
    {
        int z = NearestZoneWith(seed, TerrainKind.Blockhaus, 1);
        return z > 0 ? z : 3;
    }

    public static string Name(TerrainKind kind) =>
        kind == TerrainKind.Chateau ? "Château" : kind == TerrainKind.Blockhaus ? "Blockhaus" : "Échiquier";
}
