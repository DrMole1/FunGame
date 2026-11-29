using UnityEngine;

// V0.7.25 (Note 06) : costumes vides des skins (Resources/CostumeArt), préparés dans l'éditeur par "FunGame/Installer la V0.7.25"
// (V0725Setup) : chaque personnage, bras et jambes tombants, tête penchée, cuit en un maillage statique aplati (sans épaisseur),
// comme un costume vide. Origine du maillage : la base du cou (là où il pend au cintre), face vers +Z.
public class CostumeArt : ScriptableObject
{
    [System.Serializable]
    public class Costume
    {
        public string name;
        public Mesh mesh;
        public Material[] materials;
        public float shoulderWidth;   // largeur des épaules (m), pour l'ajuster au cintre
    }

    public Costume[] costumes = new Costume[0];

    static CostumeArt loaded;
    static bool tried;

    public static CostumeArt Load()
    {
        if (!tried)
        {
            tried = true;
            loaded = Resources.Load<CostumeArt>("CostumeArt");
        }
        return loaded;
    }
}
