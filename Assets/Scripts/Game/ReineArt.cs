using UnityEngine;

// Modèle animé de La Reine. L'asset Resources/ReineArt est créé par "FunGame/Installer La Reine"
// à partir des fichiers Meshy de Assets/Models/Dame/ (modèle riggé, marche, course, attaque).
[CreateAssetMenu(menuName = "FunGame/La Reine")]
public class ReineArt : ScriptableObject
{
    public GameObject model;
    public RuntimeAnimatorController controller;
    public float scale = 1f;
    // Monstres V1 : hauteur à ajouter au modèle pour chaque état de l'Animator, pour que ses pieds touchent le sol (les animations
    // viennent d'un autre squelette). Mesurée par "FunGame/Monstres V1/Installer".
    public string[] groundStates = new string[0];
    public float[] groundLifts = new float[0];
}
