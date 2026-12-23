using UnityEngine;

// Modèle animé d'une entité Meshy (La Tour, La Cloche). Les assets Resources/<Nom>Art sont créés par
// "FunGame/Installer les entités V0.4" à partir des fichiers de Assets/Models/<Nom>/.
[CreateAssetMenu(menuName = "FunGame/Entité animée")]
public class CreatureArt : ScriptableObject
{
    public GameObject model;
    public RuntimeAnimatorController controller;
    public float scale = 1f;
    public float lift;          // décalage vertical du modèle (m), quand les animations reprises d'un autre modèle le font flotter
    public GameObject weapon;   // arme tenue en main (La Tour : la masse barbelée), facultative
    // Yeux lumineux (La Tour) : carte d'émission, matériau qui les porte (-1 : tous) et position par rapport à l'os de la
    // tête (vers le haut, vers l'avant ; zéro : valeurs par défaut de l'entité).
    public Texture2D eyeMap;
    public int eyeSlot = -1;
    public Vector2 eyeOffset;
    // Marche (La Tour) : foulée de l'animation Walk (m/s à vitesse 1 ; zéro : valeur par défaut) et hauteur ajoutée à 'lift'
    // pendant la marche, quand cette animation n'a pas besoin de la compensation des autres.
    public float walkStride;
    public float walkLift;
    // Instants (temps normalisé, 0 à 1) où la jambe valide se pose au sol dans l'animation Walk : le son de pas y est joué.
    public float[] walkSteps;
    // Monstres V1 : hauteur à ajouter au modèle pour chaque état de l'Animator, pour que ses pieds touchent le sol (les animations
    // viennent d'un autre squelette). Mesurée par "FunGame/Monstres V1/Installer".
    public string[] groundStates = new string[0];
    public float[] groundLifts = new float[0];
}
