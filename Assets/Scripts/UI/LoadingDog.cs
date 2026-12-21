using UnityEngine;
using UnityEngine.UI;

// Chien qui galope sous le texte de chargement, centré. Unity n'anime pas les GIF : les 16 images de
// Assets/Sprite/Chien_Galop_Chargement.gif (fond noir, comme l'écran) sont rangées dans une planche de 4 x 4, lue de gauche à droite
// et de haut en bas.
public class LoadingDog : MonoBehaviour
{
    const string Sheet = "Icons/ChienGalopChargement";
    const int Columns = 4, Rows = 4;
    // Durée d'une image dans le GIF.
    const float FrameTime = 0.04f;
    // Taille à l'écran et espace sous le milieu de l'écran, où se trouve le texte (unités d'interface).
    const float Width = 300f, Height = Width * 272f / 448f, Gap = 65f;

    RawImage image;
    int frame;
    float nextAt;

    public static void Create(Transform parent)
    {
        var texture = Resources.Load<Texture2D>(Sheet);
        if (texture == null) return;
        var go = new GameObject("ChienAuGalop", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(Width, Height);
        rect.anchoredPosition = new Vector2(0f, -Gap);
        var dog = go.AddComponent<LoadingDog>();
        dog.image = go.GetComponent<RawImage>();
        dog.image.texture = texture;
        dog.image.raycastTarget = false;
        dog.Draw();
    }

    // Jamais plus d'un dessin d'avance à la fois : si la génération ralentit le jeu, le galop ralentit, il ne saute pas de dessin.
    void Update()
    {
        float now = Time.unscaledTime;
        if (now < nextAt) return;
        nextAt = now - nextAt > FrameTime ? now + FrameTime : nextAt + FrameTime;
        frame = (frame + 1) % (Columns * Rows);
        Draw();
    }

    void Draw()
    {
        image.uvRect = new Rect(frame % Columns / (float)Columns, 1f - (frame / Columns + 1f) / Rows, 1f / Columns, 1f / Rows);
    }
}
