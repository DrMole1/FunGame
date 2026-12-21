using UnityEngine;
using UnityEngine.UI;

// Bouton aussi large que haut dans une rangée (GDD 19, Note 03, V0.9.1) : la hauteur des rangées des menus dépend de l'écran, la largeur suit.
[RequireComponent(typeof(LayoutElement))]
public class SquareButton : MonoBehaviour
{
    LayoutElement element;

    void Awake() => element = GetComponent<LayoutElement>();

    void LateUpdate()
    {
        float height = ((RectTransform)transform).rect.height;
        if (height > 1f && Mathf.Abs(element.preferredWidth - height) > 0.5f) element.minWidth = element.preferredWidth = height;
    }
}
