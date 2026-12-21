using UnityEngine;
using UnityEngine.UI;

// Contour d'un bouton survolé (GDD 19, Note 06, V0.9.1) : un trait de craie blanche gribouillé à la main, comme les traits gris de
// l'Échiquier. Il part du coin en haut à gauche, fait le tour du bouton dans le sens horaire en moins d'une seconde, puis reste en
// place, sans cesse redessiné (shader FunGame/ChalkUI).
public class ChalkOutline : MaskableGraphic
{
    // Vitesse du tracé (unités d'interface par seconde), la même pour tous les boutons : "Partie Solo" est entouré en 0,75 s, soit 20 %
    // moins vite qu'avant (0,6 s). Un petit bouton est donc entouré plus tôt qu'un grand.
    const float Speed = 1166f;
    // Multiplicateur propre au bouton (MenuButtonHover.Fast).
    public float SpeedFactor = 1f;
    // Demi-largeur du ruban (le trait tremble dedans), dépassement aux coins et marge autour du bouton, en unités d'interface.
    const float HalfWidth = 7f, Overshoot = 3f, Margin = 1f;
    // Longueur à l'échelle des traits de l'Échiquier.
    const float AlongScale = 0.014f;
    static int created;

    // Longueur déjà tracée.
    float drawnLength, seed;
    bool shown;

    public static ChalkOutline Create(RectTransform target)
    {
        var go = new GameObject("ContourCraie", typeof(RectTransform), typeof(CanvasRenderer), typeof(LayoutElement));
        go.transform.SetParent(target, false);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        UiKit.Stretch((RectTransform)go.transform, -Margin);
        var outline = go.AddComponent<ChalkOutline>();
        outline.material = GameArt.ChalkUI;
        outline.raycastTarget = false;
        outline.color = Color.white;
        outline.seed = created++ * 7 % 89 + 1;
        return outline;
    }

    public void Show(bool on)
    {
        if (on == shown) return;
        shown = on;
        drawnLength = 0f;
        // Au-dessus de l'image et du texte du bouton.
        if (on) transform.SetAsLastSibling();
        SetVerticesDirty();
    }

    // Le menu se ferme : plus rien à dessiner.
    public void Hide() => Show(false);

    void Update()
    {
        if (!shown || drawnLength >= Perimeter) return;
        drawnLength += Mathf.Min(Time.unscaledDeltaTime, 0.05f) * Speed * SpeedFactor;
        SetVerticesDirty();
    }

    float Perimeter => 2f * (rectTransform.rect.width + rectTransform.rect.height);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!shown || drawnLength <= 0f) return;
        Rect r = rectTransform.rect;
        Vector2 tl = new Vector2(r.xMin, r.yMax), tr = new Vector2(r.xMax, r.yMax), br = new Vector2(r.xMax, r.yMin), bl = new Vector2(r.xMin, r.yMin);
        float left = drawnLength, along = 0f;
        Side(vh, tl, tr, ref left, ref along);
        Side(vh, tr, br, ref left, ref along);
        Side(vh, br, bl, ref left, ref along);
        Side(vh, bl, tl, ref left, ref along);
    }

    // Un côté : en entier, ou jusqu'où la main est arrivée. Il dépasse un peu à chaque bout : les traits se croisent aux coins.
    void Side(VertexHelper vh, Vector2 from, Vector2 to, ref float left, ref float along)
    {
        if (left <= 0f) return;
        float length = Vector2.Distance(from, to), drawn = Mathf.Min(length, left);
        if (length < 0.01f) return;
        Vector2 dir = (to - from) / length, side = new Vector2(-dir.y, dir.x) * HalfWidth;
        Vector2 a = from - dir * Overshoot, b = from + dir * (drawn + (drawn >= length ? Overshoot : 0f));
        float start = along, end = along + (b - a).magnitude;
        int i = vh.currentVertCount;
        Add(vh, a - side, start, -HalfWidth);
        Add(vh, a + side, start, HalfWidth);
        Add(vh, b + side, end, HalfWidth);
        Add(vh, b - side, end, -HalfWidth);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
        left -= length;
        // Les côtés ne se suivent pas exactement : chacun a son propre tremblement.
        along += length + 50f;
    }

    void Add(VertexHelper vh, Vector2 p, float along, float across)
    {
        var v = UIVertex.simpleVert;
        v.position = p;
        v.color = color;
        v.uv0 = new Vector4(along * AlongScale, across, seed, 0f);
        vh.AddVert(v);
    }
}
