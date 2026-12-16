using UnityEngine;

// V0.7.22 (Note 09) : images des tableaux des Châteaux (Assets/Sprite/Tableaux). L'asset Resources/TableauxArt les référence (elles
// restent à leur place dans le projet) ; il est tenu à jour par l'éditeur (TableauxArtSetup) dès qu'une image du dossier change.
[CreateAssetMenu(menuName = "FunGame/TableauxArt")]
public class TableauxArt : ScriptableObject
{
    public Texture2D[] images;
    // V0.7.32 (Note 02) : images des murs du Bureau L.I.V. (Assets/Sprite/Bureau_LIV_01 et 02).
    public Texture2D bureau01, bureau02;
    // V0.7.34 (Note 01) : Bureau_LIV_03 à 05, Affiche (Vestiaire) et photo de L.I.V. (porte-photo du bureau).
    public Texture2D bureau03, bureau04, bureau05, affiche, photoLiv;
    // V0.8 (17.3) : le tableau de la Salle du Tableau (Assets/Sprite/Tableau_Fille).
    public Texture2D tableauFille;
    // V0.8.2 (Note 08) : l'affiche Affiche_Attention, au-dessus des bancs du Vestiaire.
    public Texture2D afficheAttention;
    // V0.8.6 (19, Note 02) : la photo d'Anastasia (Assets/Sprite/Anastasia), dans un porte-photo du Bureau SYM.
    public Texture2D photoAnastasia;
    // V0.8.6 (19, Note 03) : empreinte de patte ensanglantée (Assets/Sprite/BloodyPaw, lisible) laissée par une chute.
    public Texture2D bloodyPaw;
    // V0.8.8 (19, Notes 01 et 12) : écriture "Work in progress" (Bureau SYM) et "Out of Order" (sous le couvercle du Rasput du Hub 0).
    public Texture2D workInProgress, outOfOrder;
    // V0.8.9 (19, Notes 01 et 05) : Photo_SYM (au mur du Bureau SYM) et le portrait de Stefan Zweig (couverture du livre SCHACHNOVELLE).
    public Texture2D photoSym, stefanZweig;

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
    public static Texture2D Bureau03 => Art != null ? cached.bureau03 : null;
    public static Texture2D Bureau04 => Art != null ? cached.bureau04 : null;
    public static Texture2D Bureau05 => Art != null ? cached.bureau05 : null;
    public static Texture2D Affiche => Art != null ? cached.affiche : null;
    public static Texture2D PhotoLiv => Art != null ? cached.photoLiv : null;
    public static Texture2D TableauFille => Art != null ? cached.tableauFille : null;
    public static Texture2D AfficheAttention => Art != null ? cached.afficheAttention : null;
    public static Texture2D PhotoAnastasia => Art != null ? cached.photoAnastasia : null;
    public static Texture2D BloodyPaw => Art != null ? cached.bloodyPaw : null;
    public static Texture2D WorkInProgress => Art != null ? cached.workInProgress : null;
    public static Texture2D OutOfOrder => Art != null ? cached.outOfOrder : null;
    public static Texture2D PhotoSym => Art != null ? cached.photoSym : null;
    public static Texture2D StefanZweig => Art != null ? cached.stefanZweig : null;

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
