using UnityEngine;

// V0.7.22 (Note 09) : images des tableaux des Châteaux (Assets/Sprite/Tableaux). L'asset Resources/TableauxArt les référence (elles
// restent à leur place dans le projet) ; il est tenu à jour par l'éditeur (TableauxArtSetup) dès qu'une image du dossier change.
[CreateAssetMenu(menuName = "FunGame/TableauxArt")]
public class TableauxArt : ScriptableObject
{
    public Texture2D[] images;
    // V0.7.32 (Note 02) : images des murs du Bureau L.I.V. (Assets/Sprite/Bureau_LIV_01 et 02).
    public Texture2D bureau01, bureau02;

    static TableauxArt cached;
    static bool loaded;

    static TableauxArt Art
    {
        get
        {
            var _ = Images;
            return cached;
        }
    }

    public static Texture2D Bureau01 => Art != null ? cached.bureau01 : null;
    public static Texture2D Bureau02 => Art != null ? cached.bureau02 : null;

    public static Texture2D[] Images
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                cached = Resources.Load<TableauxArt>("TableauxArt");
            }
            return cached != null && cached.images != null ? cached.images : System.Array.Empty<Texture2D>();
        }
    }
}
