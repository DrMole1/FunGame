using UnityEngine;

// Modèle animé de La Reine. L'asset Resources/ReineArt est créé par "FunGame/Installer La Reine"
// à partir des fichiers Meshy de Assets/Models/Dame/ (modèle riggé, marche, course, attaque).
[CreateAssetMenu(menuName = "FunGame/La Reine")]
public class ReineArt : ScriptableObject
{
    public GameObject model;
    public RuntimeAnimatorController controller;
    public float scale = 1f;
}
