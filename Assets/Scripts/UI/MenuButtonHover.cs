using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Survol d'un bouton des menus : petit son et contour tracé à la craie blanche (V0.9.1, ChalkOutline ; avant : aura beige).
// Le drapeau de la langue choisie garde son cadre beige en permanence.
public class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    static readonly Color FrameBeige = new Color(0.96f, 0.86f, 0.68f, 1f);

    Button button;
    ChalkOutline chalk;
    bool hovered, selected;

    public static void AddTo(GameObject root)
    {
        foreach (var b in root.GetComponentsInChildren<Button>(true))
            if (b.GetComponent<MenuButtonHover>() == null) b.gameObject.AddComponent<MenuButtonHover>();
    }

    // Grands boutons des menus : leur contour est tracé 50 % plus vite.
    const float FastOutline = 1.5f;
    float outlineSpeed = 1f;

    public static void Fast(GameObject button)
    {
        var hover = button.GetComponent<MenuButtonHover>();
        if (hover == null) hover = button.AddComponent<MenuButtonHover>();
        hover.outlineSpeed = FastOutline;
    }

    public bool Selected
    {
        get => selected;
        set { selected = value; Refresh(); }
    }

    // Cadre beige uni placé derrière le bouton (drapeaux), visible quand il est sélectionné.
    Graphic frame;

    public void UseFrame(Graphic beigeFrame)
    {
        frame = beigeFrame;
        frame.color = FrameBeige;
        Refresh();
    }

    void Awake() => button = GetComponent<Button>();

    public void OnPointerEnter(PointerEventData e)
    {
        if (!button.interactable) return;
        hovered = true;
        Refresh();
        GameAudio.Play2D("tick", 0.35f, 0.05f);
    }

    public void OnPointerExit(PointerEventData e)
    {
        hovered = false;
        Refresh();
    }

    // Menu fermé pendant le survol : le contour ne reste pas à la réouverture.
    void OnDisable()
    {
        hovered = false;
        if (chalk != null) chalk.Hide();
    }

    void Refresh()
    {
        if (frame != null) frame.enabled = selected;
        if (hovered && chalk == null)
        {
            chalk = ChalkOutline.Create((RectTransform)transform);
            chalk.SpeedFactor = outlineSpeed;
        }
        if (chalk != null) chalk.Show(hovered);
    }
}
