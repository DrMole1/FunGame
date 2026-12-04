using UnityEngine;

// V0.7.34 : proportions d'origine (largeur / hauteur) des images murales (Bureau L.I.V., Affiche, photo de L.I.V., texte de Piotr).
// Ces images sont ramenées à une puissance de deux à l'import pour être compressées (une image NPOT reste non compressée en WebGL,
// et le build dépassait la limite de 100 Mo de GitHub) : leur taille en jeu ne donne plus leurs proportions, lues ici.
// L'asset Resources/ImageAspects est tenu à jour par l'éditeur (V0734Setup).
public class ImageAspects : ScriptableObject
{
    public string[] names = System.Array.Empty<string>();
    public float[] aspects = System.Array.Empty<float>();

    static ImageAspects cached;
    static bool loaded;

    // Largeur / hauteur d'origine de l'image (à défaut, celle de la texture).
    public static float Of(Texture2D image)
    {
        if (image == null || image.height <= 0) return 1f;
        if (!loaded)
        {
            loaded = true;
            cached = Resources.Load<ImageAspects>("ImageAspects");
        }
        if (cached != null && cached.names != null)
            for (int i = 0; i < cached.names.Length && i < cached.aspects.Length; i++)
                if (cached.names[i] == image.name && cached.aspects[i] > 0f) return cached.aspects[i];
        return (float)image.width / image.height;
    }
}
