using UnityEngine;

// Saut du Pion (animation Meshy "Regular Jump", V0.7.28) échantillonné image par image par PionSetup : déplacement et
// rotation du corps (hanches), et rotation depuis le repos des os de ses jambes (cuisse, tibia, pied, de chaque côté),
// dans l'ordre de 'bones'. Lu par Pion quand il saute sur place.
public class PionSaut : ScriptableObject
{
    public float duration;
    public int frames;
    public string[] bones;           // noms des os, sous "JambeG" / "JambeD" du modèle
    public Vector3 hipsBind;         // hanches au repos (repère du modèle)
    public Vector3[] hipsPos;        // [frame] position des hanches
    public Quaternion[] bodyTurn;    // [frame] rotation du corps (celle des hanches depuis le repos)
    public Quaternion[] boneTurns;   // [frame * bones.Length + os] rotation de l'os depuis le repos, repère du modèle

    public int Frame(float t, out float blend)
    {
        float f = Mathf.Clamp01(t / Mathf.Max(0.0001f, duration)) * (frames - 1);
        int i = Mathf.Min(frames - 2, Mathf.FloorToInt(f));
        blend = f - i;
        return Mathf.Max(0, i);
    }
}
