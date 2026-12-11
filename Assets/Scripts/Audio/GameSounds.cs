using UnityEngine;

// Sons enregistrés (Assets/Sounds) qui remplacent les sons synthétisés de SoundBank portant la même clé.
// L'asset Resources/GameSounds est rempli par "FunGame/Configurer le jeu", ce qui inclut les fichiers dans le build.
[CreateAssetMenu(menuName = "FunGame/Sons")]
public class GameSounds : ScriptableObject
{
    // V0.8.5 : volume de certains sons (Ampoule_Clignote) relevé EnvelopeRate fois par seconde, de 0 à 1 (1 : le pic le plus fort),
    // pour caler une animation sur leurs pics. Relevé dans l'éditeur : dans le navigateur (WebGL), AudioClip.GetData ne marche pas.
    public const int EnvelopeRate = 50;

    [System.Serializable]
    public class Entry
    {
        public string key;
        public AudioClip clip;
        public float[] envelope = new float[0];
    }

    public Entry[] sounds = new Entry[0];

    public AudioClip Find(string key)
    {
        foreach (var e in sounds) if (e.key == key && e.clip != null) return e.clip;
        return null;
    }

    public float[] FindEnvelope(string key)
    {
        foreach (var e in sounds) if (e.key == key && e.envelope != null && e.envelope.Length > 0) return e.envelope;
        return null;
    }
}
