using UnityEngine;

// Réglage "Mouv. caméra" (mouvements de la caméra) du menu pause, pour les joueurs sensibles au mal des transports : de 0 à 100 % (par défaut) de
// l'inclinaison en tournant, du balancement des pas et des secousses (OrbitCamera). Propre à chaque joueur.
// Le Métronome, l'hypnose, La Cloche et les morts, éléments de jeu, n'en dépendent pas.
public static class CameraMotion
{
    const string Key = "cameraMotion";
    const float Default = 1f;
    // Les secousses (Canon, impacts) gardent au moins cette part, pour que le choc se sente toujours.
    const float MinShake = 0.3f;

    static float current = -1f;

    public static float Value
    {
        get
        {
            if (current < 0f) current = Mathf.Clamp01(PlayerPrefs.GetFloat(Key, Default));
            return current;
        }
        set
        {
            current = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(Key, current);
            // Écrit tout de suite, comme MouseSensitivity (navigateur).
            PlayerPrefs.Save();
        }
    }

    public static float Shake => Mathf.Lerp(MinShake, 1f, Value);
}
