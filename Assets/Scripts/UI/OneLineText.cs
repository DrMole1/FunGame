using UnityEngine;
using UnityEngine.UI;

// V0.8.4 (Note 01) : un texte des paramètres (titre ou option) reste toujours sur une seule ligne, dans toutes les langues : sans
// retour à la ligne, sa taille de police baisse jusqu'à ce qu'il tienne dans la largeur de son cadre (le best-fit d'Unity, lui,
// préfère passer à la ligne quand la hauteur le permet). Recalculé seulement quand le texte ou la largeur changent.
[RequireComponent(typeof(Text))]
public class OneLineText : MonoBehaviour
{
    public int maxSize = 15, minSize = 8;
    Text text;
    string lastText;
    float lastWidth = -1f;

    public static OneLineText Apply(Text t, int maxSize, int minSize = 8)
    {
        var o = t.GetComponent<OneLineText>();
        if (o == null) o = t.gameObject.AddComponent<OneLineText>();
        o.maxSize = maxSize;
        o.minSize = minSize;
        t.resizeTextForBestFit = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        o.lastText = null;
        return o;
    }

    void LateUpdate()
    {
        if (text == null) text = GetComponent<Text>();
        float width = text.rectTransform.rect.width;
        if (width <= 1f || (text.text == lastText && Mathf.Approximately(width, lastWidth))) return;
        lastText = text.text;
        lastWidth = width;
        int size = maxSize;
        var gen = text.cachedTextGeneratorForLayout;
        while (size > minSize)
        {
            text.fontSize = size;
            var settings = text.GetGenerationSettings(new Vector2(width, text.rectTransform.rect.height));
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (gen.GetPreferredWidth(text.text, settings) / text.pixelsPerUnit <= width) break;
            size--;
        }
        text.fontSize = size;
    }
}
